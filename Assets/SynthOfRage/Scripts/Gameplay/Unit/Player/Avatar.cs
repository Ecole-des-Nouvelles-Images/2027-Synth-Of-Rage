using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using UnityEngine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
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
        [SerializeField] private MovementSpace startingMovementSpace;

        private MovementSpace currentMovementSpace;
        private bool hasStarted;

        public MovementSpace CurrentMovementSpace => currentMovementSpace;
        
        
        // protected override void Awake()
        // {
        //     base.Awake();
        // }

        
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

        protected override void Start()
        {
            base.Start();

            if (FSM == null)
                throw new System.Exception("FSM is not recovered by Avatar");

            // The whole moveset (states + data assets + command mapping) is declared in the inspector
            // State entries; FSM.Init asks the unit (CreateState) which behavior class pairs with each StateSO.
            FSM.Init(this, StateEntries);

            hasStarted = true;
            RegisterStartingMovementSpace();
        }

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

        /// <summary>
        /// MovementSpace ownership callback. Avatar only stores the current owner;
        /// the active state performs all movement and boundary calculations.
        /// </summary>
        public void OnMovementSpaceChanged(MovementSpace newMovementSpace)
        {
            currentMovementSpace = newMovementSpace;
        }

        /// <summary>
        /// MovementSpace calls this interface on the Avatar component. The actual
        /// rotation interpolation is delegated to the active movement state.
        /// </summary>
        public void ApplyMovementSpaceRotation(
            Quaternion sourceRotation,
            Quaternion targetRotation,
            float blendProgress,
            float maxProgressSpeed,
            float deltaTime)
        {
            if (FSM?.CurrentState is IMovementSpaceRotationReceiver receiver)
            {
                receiver.ApplyMovementSpaceRotation(
                    sourceRotation,
                    targetRotation,
                    blendProgress,
                    maxProgressSpeed,
                    deltaTime);
            }
        }

        public void SetMovementSpaceRotation(Quaternion rotation)
        {
            if (FSM?.CurrentState is IMovementSpaceRotationReceiver receiver)
                receiver.SetMovementSpaceRotation(rotation);
            else
                transform.rotation = rotation;
        }

        /// <summary>
        /// Resolve the Move command payload before the FSM updates the target state.
        /// Avatar remains the bridge; directional movement is still calculated by AvatarStateMove.
        /// </summary>
        public override BaseState ProcessCommand(InputCommand command)
        {
            if (command.Type == SynthOfRage.Scripts.Gameplay.Common.InputCommands.ECommandType.Move
                && FSM != null
                && FSM.States != null
                && FSM.States.TryGet(SynthOfRage.Scripts.Gameplay.Common.InputCommands.ECommandType.Move, out BaseState moveState)
                && moveState is AvatarStateMove move)
            {
                move.SetMoveInput(command.Context);
            }

            return base.ProcessCommand(command);
        }

        /// <summary>
        /// Pair each state asset with the Avatar's behavior class. Every SO type is mapped explicitly;
        /// an unmapped type returns <c>null</c> (<see cref="FSM.Init"/> logs an error and skips the entry).
        /// (Foes can reuse the same assets with their own mapping.)
        /// </summary>
        public override BaseState CreateState(StateSO data, FSM fsm) => data switch
        {
            IdleStateSO => new AvatarStateIdle(fsm),
            HitStunStateSO => new AvatarStateHitStun(fsm),
            SpecialStateSO => new AvatarStateSpecial(fsm),
            MoveStateSO => new AvatarStateMove(fsm),
            JumpStateSO => new AvatarStateJump(fsm),
            DashStateSO => new AvatarStateDash(fsm),
            AttackStateSO { HasRoute: true } => new RoutedState(fsm),
            AttackStateSO => new ChainableState(fsm),
            GenericStateSO => new GenericState(fsm),
            _ => null
        };

        // protected override void Update()
        // {
        //     base.Update();
        // }
    }
}