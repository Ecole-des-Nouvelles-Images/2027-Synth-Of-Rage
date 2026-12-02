using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Managers;
using SynthOfRage.Scripts.Gameplay.Unit;
using SynthOfRage.Scripts.Gameplay.Unit.Player.States;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// The generic <i>Finite State Machine</i> all <see cref="UnitBase"/> will use.<br/>
    /// It can be interpreted as a motor that only execute the appropriate logic, depending on a desired state.<br/>
    /// </summary>
    public class FSM: MonoBehaviour
    {
        public FrameClock FrameClock { get; private set; } = new();
        public UnitBase Context { get; private set; }
        public StateCollection States { get; private set; }
        public BaseState CurrentState { get; private set; }
        public BaseState DefaultState { get; private set; } = null;

        private InputBuffer InputBuffer => Context.InputBuffer;

        private bool _isRunning = false;
        private bool IsRunning {
            get => _isRunning;
            set {
                if (!value && _isRunning) Log.Info($"{Context.GetType().Name}'s FSM has been halted") ;
                else if (!value) Log.Info($"{Context.GetType().Name}'s FSM is not running");

                _isRunning = value;
            }
        }

        private InputCommand _incomingCommand;
        private BaseState _targetState;

        private void Awake()
        {
            _isRunning = false;
        }

        protected void FixedUpdate()
        {
            if (!IsRunning) {
                return;
            }

            FrameClock.Tick();

            _incomingCommand = Context.InputBuffer.Consume();
            _targetState = Context.ProcessCommand(_incomingCommand);

            if (_targetState == CurrentState)
                CurrentState.UpdateState();
            else
                SwitchState(_targetState);
        }

        /// <summary>Initialize the <c>FSM</c> and make it ready to be run.</summary>
        /// <param name="context">The "<i>parent</i>" <see cref="Unit"/> object the <c>FSM</c> run alongside on.</param>
        /// <param name="stateList">A list of <see cref="InputCommand"/> types and <see cref="BaseState"/> pair that will form the <c>FSM</c> <see cref="StateCollection"/></param>
        public void Init(UnitBase context, List<(ECommandType, BaseState)> stateList)
        {
            Context = context;
            States = new StateCollection(stateList);
            DefaultState = States.GetByValue<AvatarStateIdle>();
            CurrentState = States.GetByKey(ECommandType.Idle);
            IsRunning = true;
        }

        private void SwitchState(BaseState newActiveState)
        {
            CurrentState.ExitState();
            CurrentState = newActiveState;
            FrameClock.ResetCount();
            CurrentState.EnterState();
        }

        private void EndState()
        {
            SwitchState(DefaultState);
        }
    }
}
