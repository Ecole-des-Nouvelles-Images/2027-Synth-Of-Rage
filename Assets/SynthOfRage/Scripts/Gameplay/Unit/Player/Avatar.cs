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
    [RequireComponent(typeof(AvatarController), typeof(CharacterController))]
    public class Avatar : UnitBase, IMovementSpaceParticipant, IMovementSpaceRotationReceiver
    {
        [Header("Movement Space")]
        [SerializeField]
        private MovementSpace startingMovementSpace;

        private MovementSpace currentMovementSpace;
        private bool hasStarted;

        private float stableBlendProgress;
        private bool hasStableBlendProgress;

        private CharacterController characterController;

        [Header("Elevator Transport")]
        [Tooltip("Allows external moving platforms, such as elevators, to move this Avatar through its CharacterController.")]
        [SerializeField]
        private bool allowElevatorTransport = true;

        private bool isElevatorTransporting;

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

        public bool IsElevatorTransporting => isElevatorTransporting;

        #region Unity Lifecycle

        // protected override void Awake()
        // {
        //     base.Awake();
        // }

        protected override void Start()
        {
            base.Start();

            characterController = GetComponent<CharacterController>();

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
            EndElevatorTransport();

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
        /// Resolve the Move command payload before the FSM updates the target state.
        /// Avatar remains the bridge; directional movement is still calculated by AvatarStateMove.
        /// </summary>
        public override BaseState ProcessCommand(InputCommand command)
        {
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
            EAttackBehavior.LightAttackA => new AvatarStateLightAttackBase(fsm),
            EAttackBehavior.LightAttackA2 => new AvatarStateLightAttack2(fsm),
            EAttackBehavior.LightAttackA3 => new AvatarStateLightAttack3(fsm),
            EAttackBehavior.LightAttackA4 => new AvatarStateLightAttack4(fsm),
            EAttackBehavior.HeavyAttackBase => new AvatarStateHeavyAttackBase(fsm),
            EAttackBehavior.AirLightAttack => new AvatarStateAirLightAttack(fsm),
            EAttackBehavior.AirHeavyAttack => new AvatarStateAirHeavyAttack(fsm),
            _ => throw new ArgumentException("[Avatar::CreateAttackState] Wrong StateSO:EAttackBehavior supplied")
        };

        #region Movement Space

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

        #region Elevator Transport

        /// <summary>
        /// Starts external elevator transport.
        /// The Avatar remains in its current FSM state; the elevator displacement
        /// is applied separately through the CharacterController.
        /// </summary>
        /// <returns>True if transport was successfully started.</returns>
        public bool BeginElevatorTransport()
        {
            if (!allowElevatorTransport)
                return false;

            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
                return false;

            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (characterController == null || !characterController.enabled)
                return false;

            isElevatorTransporting = true;
            return true;
        }

        /// <summary>
        /// Applies the elevator's world-space displacement to the Avatar.
        /// CharacterController.Move preserves collision handling while allowing
        /// the elevator to carry the Avatar independently of its movement state.
        /// </summary>
        public void ApplyElevatorTransportMovement(Vector3 worldDisplacement)
        {
            if (!isElevatorTransporting || !allowElevatorTransport)
                return;

            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                EndElevatorTransport();
                return;
            }

            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (characterController == null || !characterController.enabled)
            {
                EndElevatorTransport();
                return;
            }

            if (worldDisplacement.sqrMagnitude <= 0.0000001f)
                return;

            characterController.Move(worldDisplacement);
        }

        /// <summary>
        /// Stops external elevator transport.
        /// Does not modify the Avatar's FSM, velocity or MovementSpace.
        /// </summary>
        public void EndElevatorTransport()
        {
            isElevatorTransporting = false;
        }

        #endregion
    }
}