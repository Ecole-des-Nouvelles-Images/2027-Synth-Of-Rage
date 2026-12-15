using System;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using UnityEngine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Gameplay.Unit.Player.States;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    /// <summary>
    /// The main class that represents the player.
    /// Act as a hub or context for all other required components and gameplay logic
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(AvatarController), typeof(CharacterController))]
    public class Avatar : UnitBase, IMovementSpaceParticipant, IMovementSpaceRotationReceiver
    {
        [Header("Movement Space")] [SerializeField]
        private MovementSpace startingMovementSpace;

        private MovementSpace currentMovementSpace;
        private bool hasStarted;

        private float stableBlendProgress;
        private bool hasStableBlendProgress;

        private CharacterController characterController;
        private SpriteRenderer spriteRenderer;
        private AvatarHurtbox avatarHurtbox;
        private Vector3 hitboxInitialLocalScale;
        private bool hitboxFacingInitialized;
        private Vector3 pendingExternalMovement;
        private bool movementLocked;

        /// <summary>True while external gameplay temporarily locks Avatar locomotion.</summary>
        public bool MovementLocked => movementLocked;

        /// <summary>
        /// Latest directional input received from the Move command. Kept by Avatar so
        /// movement states can transition without losing the dash direction.
        /// </summary>
        public Vector2 LastMoveInput { get; private set; }

        /// <summary>
        /// Last actual horizontal world-space velocity produced by a movement state.
        /// Used to carry a portion of the current momentum into Jump.
        /// </summary>
        public Vector3 HorizontalVelocity { get; set; }

        public MovementSpace CurrentMovementSpace => currentMovementSpace;

        #region Unity Lifecycle

        // protected override void Awake()
        // {
        //     base.Awake();
        // }

        protected override void Start()
        {
            base.Start();

            characterController = GetComponent<CharacterController>();
            InitializeHitboxFacing();

            if (FSM == null)
                throw new System.Exception("FSM is not recovered by Avatar");

            // The whole moveset (states + data assets + command mapping) is declared in the inspector
            // State entries; FSM.Init asks the unit (CreateState) which behavior class pairs with each StateSO.
            FSM.Init(this, StateEntries);

            hasStarted = true;
            RegisterStartingMovementSpace();
        }

        // protected override void Update()
        // {
        //     base.Update();
        // }

        private void OnEnable()
        {
            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (hasStarted)
                RegisterStartingMovementSpace();
        }

        private void OnDisable()
        {
            pendingExternalMovement = Vector3.zero;

            if (currentMovementSpace != null)
            {
                currentMovementSpace.UnregisterPlayer(gameObject);
                currentMovementSpace = null;
            }

            hasStableBlendProgress = false;
            stableBlendProgress = 0f;
        }

        #endregion

        /// <summary>
        /// Cache the hitbox's original local scale. SpriteRenderer.flipX only flips
        /// the sprite, not child Transforms, so the hitbox scale must be mirrored.
        /// </summary>
        private void InitializeHitboxFacing()
        {
            if (!spriteRenderer)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);

            if (!avatarHurtbox)
                avatarHurtbox = GetComponentInChildren<AvatarHurtbox>(true);

            if (!avatarHurtbox)
            {
                Log.Warn($"[{nameof(Avatar)}] No AvatarHurtbox found in the child hierarchy.", this);
                return;
            }

            hitboxInitialLocalScale = avatarHurtbox.transform.localScale;
            hitboxFacingInitialized = true;
            UpdateHitboxFacing();
        }

        /// <summary>
        /// Runs after animation evaluation so the hitbox follows the final flipX value.
        /// </summary>
        private void LateUpdate()
        {
            if (!hitboxFacingInitialized || !avatarHurtbox || !spriteRenderer)
                return;

            UpdateHitboxFacing();
        }

        private void UpdateHitboxFacing()
        {
            Vector3 localScale = hitboxInitialLocalScale;
            localScale.x = Mathf.Abs(localScale.x) * (spriteRenderer.flipX ? -1f : 1f);

            avatarHurtbox.transform.localScale = localScale;
        }

        /// <summary>
        /// Resolve the Move command payload before the FSM updates the target state.
        /// Avatar remains the bridge; directional movement is still calculated by AvatarStateMove.
        /// </summary>
        public override BaseState ProcessCommand(InputCommand command)
        {
            if (movementLocked)
            {
                if (command.Type == ECommandType.Move)
                {
                    LastMoveInput = Vector2.zero;

                    if (FSM != null && FSM.States != null &&
                        FSM.States.TryGet(ECommandType.Move, out BaseState lockedMoveState) &&
                        lockedMoveState is AvatarStateMove lockedMove)
                    {
                        lockedMove.SetMoveInput(Vector2.zero);
                    }

                    return FSM != null ? FSM.CurrentState : null;
                }

                if (command.Type == ECommandType.Jump || command.Type == ECommandType.Dash)
                    return FSM != null ? FSM.CurrentState : null;
            }

            if (command.Type == ECommandType.Move)
            {
                LastMoveInput = command.Context;

                if (FSM && FSM.States != null && FSM.States.TryGet(ECommandType.Move, out BaseState moveState) && moveState is AvatarStateMove move)
                    move.SetMoveInput(command.Context);
            }
            else if (command.IsEmpty)
            {
                LastMoveInput = Vector2.zero;
            }

            if (command.Type == ECommandType.Jump
                && FSM != null
                && FSM.States != null
                && FSM.States.TryGet(ECommandType.Jump, out BaseState jumpState)
                && jumpState is AvatarStateJump jump
                && !jump.CanStartJump())
            {
                return FSM.CurrentState;
            }

            if (command.Type == ECommandType.Dash
                && FSM != null
                && FSM.States != null
                && FSM.States.TryGet(ECommandType.Dash, out BaseState dashState)
                && dashState is AvatarStateDash dash
                && !dash.CanStartDash())
            {
                return FSM.CurrentState;
            }

            return base.ProcessCommand(command);
        }

        /// <summary>
        /// Pair each state's data asset with the Avatar's behavior class. Every SO type is mapped explicitly;
        /// attack assets are further dispatched on their <see cref="AttackStateSO.Behavior"/> tag (see
        /// <see cref="CreateAttackState"/>); an unmapped type returns <c>null</c> (<see cref="FSM.Init"/> logs an
        /// error and skips the entry). (Foes can reuse the same assets with their own mapping.)
        /// </summary>
        public override BaseState CreateState(StateSO data, FSM fsm) => data switch
        {
            IdleStateSO => new AvatarStateIdle(fsm, this, GetComponent<CharacterController>()),
            HitStunStateSO => new AvatarStateHitStun(fsm),
            SpecialStateSO => new AvatarStateSpecial(fsm),
            MoveStateSO => new AvatarStateMove(fsm, this, GetComponent<CharacterController>(), GetComponentInChildren<SpriteRenderer>()),
            JumpStateSO => new AvatarStateJump(fsm, this, GetComponent<CharacterController>()),
            DashStateSO => new AvatarStateDash(fsm, this, GetComponent<CharacterController>(), GetComponentInChildren<SpriteRenderer>()),
            AttackStateSO a => CreateAttackState(a, fsm),
            _ => throw new ArgumentException("[Avatar::CreateState] Unknow StateSO type supplied")
        };

        /// <summary>
        /// Pick the concrete attack behavior from the asset's <see cref="AttackStateSO.Behavior"/> tag:
        /// every combo hit is a plain <see cref="AttackMeleeStateSO"/>, the tag alone says which
        /// <c>AvatarState*</c> class plays it. Chaining/routing mechanics are inherited from
        /// <see cref="BaseState"/> and driven by the asset's data, so they never constrain the class choice.
        /// Untagged (<see cref="EAttackBehavior.Generic"/>) or unknown tags return <c>null</c> — <see cref="FSM.Init"/>
        /// logs an error and skips the entry, forcing every attack asset to declare a concrete behavior.
        /// </summary>
        private static BaseState CreateAttackState(AttackStateSO data, FSM fsm) => data.Behavior switch
        {
            EAttackBehavior.LightAttackA => new AvatarStateLightAttackBaseA(fsm),
            EAttackBehavior.LightAttackA2 => new AvatarStateLightAttackA2(fsm),
            EAttackBehavior.LightAttackA3 => new AvatarStateLightAttackA3(fsm),
            EAttackBehavior.LightAttackA4 => new AvatarStateLightAttackA4(fsm),
            EAttackBehavior.HeavyAttackBase => new AvatarStateHeavyAttackBaseA(fsm),
            EAttackBehavior.HeavyAttackA2 => new AvatarStateHeavyAttackA2(fsm),
            EAttackBehavior.AirLightAttack => new AvatarStateAirLightAttack(fsm),
            EAttackBehavior.AirHeavyAttack => new AvatarStateAirHeavyAttack(fsm),
            _ => throw new ArgumentException("[Avatar::CreateAttackState] Wrong StateSO:EAttackBehavior supplied")
        };

        #region Movement Space

        /// <summary>
        /// Processes MovementSpace transitions after every FSM state tick.
        /// This keeps blends and boundary constraints active during attacks, hitstun
        /// and other states that do not implement their own locomotion.
        /// </summary>
        public override void OnPostFixedUpdate()
        {
            if (!isActiveAndEnabled ||
                characterController == null ||
                !characterController.enabled)
                return;

            MovementSpace movementSpace = currentMovementSpace;
            if (movementSpace == null)
                return;

            movementSpace.ProcessPlayer(gameObject);

            // ProcessPlayer can transfer ownership to the target MovementSpace.
            movementSpace = currentMovementSpace;
            if (movementSpace == null)
                return;

            Vector3 constrainedPosition =
                movementSpace.BoundaryConstraintCalculation(transform.position, gameObject);
            Vector3 correction = constrainedPosition - transform.position;

            if (correction.sqrMagnitude > 0.000001f && characterController.enabled)
                characterController.Move(correction);
        }

        /// <summary>
        /// Sets the initial MovementSpace. Call this after Instantiate and before
        /// Start, or at runtime to transfer the Avatar to another starting space.
        /// </summary>
        public void SetStartingMovementSpace(MovementSpace movementSpace)
        {
            SetMovementSpace(movementSpace);
        }

        /// <summary>
        /// Transfers this Avatar to another MovementSpace.
        /// Unregisters it from its previous MovementSpace before registering it
        /// with the new one.
        /// Can be called before Start or at runtime.
        /// </summary>
        public void SetMovementSpace(MovementSpace movementSpace)
        {
            if (startingMovementSpace == movementSpace &&
                currentMovementSpace == movementSpace)
                return;

            // Unregister from the previous MovementSpace.
            if (currentMovementSpace != null && currentMovementSpace != movementSpace)
            {
                currentMovementSpace.UnregisterPlayer(gameObject);
                currentMovementSpace = null;
            }

            // Store the new MovementSpace as the Avatar's starting/current owner.
            startingMovementSpace = movementSpace;

            // If called before Start, registration will happen in Start.
            if (!hasStarted)
                return;

            if (movementSpace == null)
            {
                currentMovementSpace = null;
                hasStableBlendProgress = false;
                stableBlendProgress = 0f;
                return;
            }

            // Register only if this MovementSpace does not already own the Avatar.
            if (currentMovementSpace != movementSpace)
                movementSpace.RegisterPlayer(gameObject);

            hasStableBlendProgress = false;
            stableBlendProgress = 0f;
        }

        /// <summary>
        /// Compatibility overload for callers that provide the MovementSpace Transform.
        /// The MovementSpace component must be on the provided GameObject or one of its parents.
        /// </summary>
        public void SetMovementSpace(Transform movementSpaceTransform)
        {
            if (movementSpaceTransform == null)
            {
                SetMovementSpace((MovementSpace)null);
                return;
            }

            MovementSpace movementSpace =
                movementSpaceTransform.GetComponent<MovementSpace>();

            if (movementSpace == null)
                movementSpace = movementSpaceTransform.GetComponentInParent<MovementSpace>();

            if (movementSpace == null)
            {
                Log.Error(
                    $"[{nameof(Avatar)}] No MovementSpace component found on '{movementSpaceTransform.name}' or its parents.",
                    this);
                return;
            }

            SetMovementSpace(movementSpace);
        }

        private void RegisterStartingMovementSpace()
        {
            if (startingMovementSpace == null)
            {
                Log.Error($"[{nameof(Avatar)}] No Starting Movement Space assigned on {name}.", this);
                return;
            }

            // Avoid registering twice if the Avatar is already owned by this space.
            if (currentMovementSpace == startingMovementSpace)
                return;

            if (currentMovementSpace != null)
            {
                currentMovementSpace.UnregisterPlayer(gameObject);
                currentMovementSpace = null;
            }

            startingMovementSpace.RegisterPlayer(gameObject);
        }

        /// <summary>
        /// MovementSpace ownership callback. Avatar only stores the current owner;
        /// the active state performs all movement and boundary calculations.
        /// </summary>
        public void OnMovementSpaceChanged(MovementSpace newMovementSpace)
        {
            currentMovementSpace = newMovementSpace;
        }

        /// <summary>
        /// MovementSpace calls this interface on Avatar. Rotation interpolation is
        /// shared Avatar behavior, so it remains continuous independently of the active state.
        /// </summary>
        public void ApplyMovementSpaceRotation(
            Quaternion sourceRotation,
            Quaternion targetRotation,
            float blendProgress,
            float maxProgressSpeed,
            float deltaTime)
        {
            if (!hasStableBlendProgress)
            {
                float totalAngle = Quaternion.Angle(sourceRotation, targetRotation);
                float currentAngle = Quaternion.Angle(sourceRotation, transform.rotation);
                stableBlendProgress = totalAngle <= 0.001f
                    ? 0f
                    : Mathf.Min(blendProgress, Mathf.Clamp01(currentAngle / totalAngle));
                hasStableBlendProgress = true;
            }

            stableBlendProgress = Mathf.MoveTowards(
                stableBlendProgress,
                blendProgress,
                maxProgressSpeed * deltaTime);

            transform.rotation = Quaternion.Slerp(
                sourceRotation,
                targetRotation,
                Mathf.Clamp01(stableBlendProgress));
        }

        public void SetMovementSpaceRotation(Quaternion rotation)
        {
            transform.rotation = rotation;
            stableBlendProgress = 0f;
            hasStableBlendProgress = false;
        }

        #endregion

        /// <summary>
        /// Immediately cancels state-driven and externally queued movement.
        /// Returns the Avatar to its default FSM state without disabling its
        /// MovementSpace registration or CharacterController.
        /// </summary>
        /// <summary>
        /// Locks or restores locomotion without disabling or stopping the FSM.
        /// Movement states continue ticking their state timers while their physical simulation is held.
        /// </summary>
        public void SetMovementLocked(bool locked)
        {
            movementLocked = locked;
            HorizontalVelocity = Vector3.zero;
            VerticalVelocity = 0f;
            LastMoveInput = Vector2.zero;
            pendingExternalMovement = Vector3.zero;

            if (FSM != null && FSM.States != null &&
                FSM.States.TryGet(ECommandType.Move, out BaseState moveState) &&
                moveState is AvatarStateMove move)
            {
                move.SetMoveInput(Vector2.zero);
            }
        }

        public void CancelMovementImmediately()
        {
            HorizontalVelocity = Vector3.zero;
            VerticalVelocity = 0f;
            LastMoveInput = Vector2.zero;
            pendingExternalMovement = Vector3.zero;

            if (FSM != null && FSM.IsRunning && FSM.DefaultState != null)
                FSM.ForceState(FSM.DefaultState);
        }

        #region External Movement

        /// <summary>
        /// Queues displacement supplied by an external moving platform.
        /// The displacement is accumulated until the next FixedUpdate and
        /// applied before the FSM performs the Avatar's normal state movement.
        /// </summary>
        public void QueueExternalMovement(Vector3 displacement)
        {
            if (!isActiveAndEnabled ||
                !gameObject.activeInHierarchy ||
                displacement.sqrMagnitude <= 0.0000001f)
                return;

            pendingExternalMovement += displacement;
        }

        /// <summary>
        /// Runs before the FSM FixedUpdate (see DefaultExecutionOrder).
        /// Applies queued platform displacement through the CharacterController
        /// in the same physics tick as the normal Avatar state movement.
        /// </summary>
        private void FixedUpdate()
        {
            if (movementLocked || pendingExternalMovement.sqrMagnitude <= 0.0000001f)
            {
                pendingExternalMovement = Vector3.zero;
                return;
            }

            Vector3 displacement = pendingExternalMovement;
            pendingExternalMovement = Vector3.zero;

            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (characterController != null && characterController.enabled)
                characterController.Move(displacement);
        }

        #endregion
    }
}