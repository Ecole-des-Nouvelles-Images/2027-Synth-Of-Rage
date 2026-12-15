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
        [Header("Movement Space")] [SerializeField]
        private MovementSpace startingMovementSpace;

        [Header("Combo grace")]
        [Tooltip("Allow chain inputs to continue a combo for a few frames (per-asset ComboTable GraceFrames) after an attack completed naturally, while in Idle. Off = combos require the input during the attack's cancellable phases only.")]
        [SerializeField] private bool _comboGraceEnabled = true;

        /// <inheritdoc />
        public override bool ComboGraceEnabled => _comboGraceEnabled;

        private MovementSpace currentMovementSpace;
        private bool hasStarted;

        private float stableBlendProgress;
        private bool hasStableBlendProgress;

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

            if (FSM == null)
                throw new Exception("FSM is not recovered by Avatar");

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
            if (hasStarted)
                RegisterStartingMovementSpace();
        }

        private void OnDisable()
        {
            if (currentMovementSpace != null)
                currentMovementSpace.UnregisterPlayer(gameObject);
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
            else if (command.IsEmpty) {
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
        /// Sets the initial MovementSpace. Call this after Instantiate and before
        /// Start, or at runtime to transfer the Avatar to another starting space.
        /// </summary>
        public void SetStartingMovementSpace(MovementSpace movementSpace)
        {
            if (startingMovementSpace == movementSpace)
                return;

            if (currentMovementSpace != null)
                currentMovementSpace.UnregisterPlayer(gameObject);

            startingMovementSpace = movementSpace;

            if (hasStarted)
                RegisterStartingMovementSpace();
        }

        private void RegisterStartingMovementSpace()
        {
            if (startingMovementSpace == null)
            {
                Log.Error($"[{nameof(Avatar)}] No Starting Movement Space assigned on {name}.", this);
                return;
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
    }
}