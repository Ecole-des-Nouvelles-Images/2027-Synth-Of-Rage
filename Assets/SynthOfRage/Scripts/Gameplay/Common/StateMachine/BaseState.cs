using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// A <i>State</i> represent every single action a <see cref="Unit"/> can do.
    /// <c>BaseState</c> inheritors will implement the functionalities of each behavior but are still data-driven through <see cref="StateSO"/>.
    /// </summary>
    public abstract class BaseState
    {
        /// <summary>
        /// The data asset <c>ScriptableObject</c> driving this state's behavior, assigned during the <see cref="FSM.Init"/>.
        /// </summary>
        public StateSO StateData { get; set; }

        /// <summary>
        /// The parent <see cref="FSM"/> owning the state instance and providing additional context.
        /// </summary>
        protected FSM Context;

        private int _execDuration;

        /// <summary>
        /// Base constructor inherited by all derived classes
        /// </summary>
        /// <param name="context">The <see cref="FSM"/> object to pass along</param>
        protected BaseState(FSM context)
        {
            Context = context;
        }

        public abstract void EnterState();

        public virtual void UpdateState()
        {
            _execDuration++;
        }

        public virtual void ExitState()
        {

        }
    }
}
