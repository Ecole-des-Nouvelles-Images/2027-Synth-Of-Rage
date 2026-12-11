using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// A <i>State</i> represent every single action a <see cref="Unit"/> can do.
    /// <see cref="BaseState"/> inheritors will implement the functionalities of each behavior but are still data-driven through <see cref="StateSO"/>.
    /// </summary>
    public abstract class BaseState
    {
        /// <summary>
        /// The data asset <see cref="UnityEngine.ScriptableObject"/> driving this state's behavior, assigned during the <see cref="FSM.Init"/>.
        /// </summary>
        public StateSO StateData { get; set; }

        /// <summary>
        /// Cancel bar of this state, read live from <see cref="StateData"/> (<see cref="StateSO.CancelPriority"/>) so it is
        /// always in sync with the asset: an incoming command only preempts this state (when cancellable at the current
        /// frame) if the command's priority reaches this value. 0 while no data asset is assigned.
        /// </summary>
        public int CancelPriority => StateData ? StateData.CancelPriority : 0;

        /// <summary>
        /// The parent <see cref="StateMachine.FSM"/> owning the state instance and providing additional context.
        /// </summary>
        protected FSM FSM;

        private int _execDuration;

        /// <summary>
        /// Number of <see cref="UpdateState"/> calls since this state was entered.<br/>
        /// Aligned with <see cref="FSM.FrameClock"/>: 0 on the entry frame, 1 on the first update frame.
        /// </summary>
        public int ExecDuration => _execDuration;

        internal void ResetExecDuration()
        {
            _execDuration = 0;
        }

        /// <summary>
        /// Base constructor inherited by all derived classes
        /// </summary>
        /// <param name="fsm">The <see cref="StateMachine.FSM"/> object to pass along</param>
        protected BaseState(FSM fsm)
        {
            FSM = fsm;
        }

        public virtual void EnterState() {}

        public virtual void UpdateState()
        {
            _execDuration++;
        }

        /// <summary>
        /// Check if an incomming command is actually part of combo and resolves the next target state from the combo chain.<br/>
        /// Checked by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand">UnitBase.ResolveCommand</see> before the direct command map.
        /// </summary>
        /// <param name="command">The command consumed this frame.</param>
        /// <param name="next">The chained target state, <c>null</c> if command can't be resolved into a state.</param>
        /// <remarks>Default implementation never chains.</remarks>
        public virtual bool TryChain(InputCommand command, out BaseState next)
        {
            next = null;
            return false;
        }

        public virtual void ExitState()
        {

        }
    }
}
