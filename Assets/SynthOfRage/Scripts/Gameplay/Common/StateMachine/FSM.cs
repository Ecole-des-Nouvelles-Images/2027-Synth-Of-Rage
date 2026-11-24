using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using SynthOfRage.Scripts.Gameplay.Unit;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// The generic <i>Finite State Machine</i> all <see cref="UnitBase"/> will use.<br/>
    /// It can be interpreted as a motor that only execute the appropriate logic, depending on a desired state.<br/>
    /// </summary>
    public class FSM: MonoBehaviour
    {
        public UnitBase Context { get; private set; }
        public StateCollection States { get; private set; }
        public BaseState CurrentState { get; private set; }

        private bool _isRunning;

        public void Init(List<Type> stateList)
        {
            foreach (Type type in stateList)
            {
                States = new StateCollection();

                if (!typeof(BaseState).IsAssignableFrom(type) || type.IsAbstract)
                    throw new ArgumentException($"[FSM] Init: BaseState derivative type {type?.Name} is invalid.", nameof(stateList));

                BaseState state = (BaseState)Activator.CreateInstance(type, this);
                States.Add(state);
            }
        }

        protected void FixedUpdate()
        {
            // TODO: pseudo
            /*
             * if (!_isRunning) return;
             *
             * if (inputCommandBuffer.Length > 0)
             * {
             *      var newActiveState = ProcessCommand(...);
             *
             * }
             */
        }

        private void SwitchState(BaseState newActiveState)
        {
            throw new NotImplementedException();
        }

        private void ProcessCommand()
        {
            throw new NotImplementedException();
        }
    }
}
