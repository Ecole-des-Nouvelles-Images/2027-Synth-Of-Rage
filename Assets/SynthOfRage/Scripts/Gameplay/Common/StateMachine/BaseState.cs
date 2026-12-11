using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// A <i>State</i> represent every single action a <see cref="Unit"/> can do.
    /// <see cref="BaseState"/> inheritors implement the concrete functionalities of each behavior; the shared
    /// mechanics — combo chaining (<see cref="TryChain"/>) and payload routing (<see cref="ResolveOutput"/>) — live
    /// here and are purely data-driven through <see cref="StateSO"/>: they activate only when the asset implements
    /// <see cref="IChainable"/>/<see cref="IRoutable"/>, so concrete states inherit them without any intermediate base class.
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
        /// Check if an incoming command is actually part of a combo and resolves the next target state from the combo chain.<br/>
        /// Checked by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand">UnitBase.ResolveCommand</see> before the direct command map.
        /// </summary>
        /// <param name="command">The command consumed this frame.</param>
        /// <param name="next">The chained target state, <c>null</c> if command can't be resolved into a state.</param>
        /// <remarks>Data-driven: chains only when <see cref="StateData"/> implements <see cref="IChainable"/> with a chain table;
        /// the first <see cref="ChainEntry"/> whose command matches and whose [MinFrame, MaxFrame] window contains the current
        /// <see cref="ExecDuration"/> wins. Never chains otherwise.</remarks>
        public virtual bool TryChain(InputCommand command, out BaseState next)
        {
            next = null;

            if (StateData is not IChainable chainable || chainable.Chain == null)
                return false;

            foreach (ChainEntry entry in chainable.Chain.Entries)
            {
                if (!MatchesChainWindow(entry, command.Type))
                    continue;

                return entry.Next && FSM.States.TryGetByData(entry.Next, out next);
            }

            return false;
        }

        /// <summary>
        /// Resolve a command payload (<see cref="InputCommand.OutputStateID"/>) into the concrete variant state to run:
        /// looks the id up in the <see cref="IRoutable"/> route table on <see cref="StateData"/> and resolves the matching
        /// asset to a live state instance. Unknown/absent id, missing target or non-routable asset falls back to this state itself.
        /// </summary>
        /// <remarks>Called by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand">UnitBase.ResolveCommand</see>
        /// when <see cref="InputCommand.HasMultipleOutputs"/> is true and the command-mapped state's asset is <see cref="IRoutable"/>.
        /// Override in concrete states that resolve payloads differently.</remarks>
        public virtual BaseState ResolveOutput(int outputId)
        {
            if (StateData is IRoutable { Route: not null } routable)
            {
                StateSO variant = routable.Route.Resolve(outputId);
                if (variant && FSM.States.TryGetByData(variant, out BaseState target))
                    return target;
            }

            return this;
        }

        /// <summary>
        /// True when <paramref name="entry"/> can trigger right now: <paramref name="commandType"/> is the command this branch
        /// listens for, and the current frame (<see cref="ExecDuration"/>) falls inside the branch's input window.
        /// The window opens at <see cref="ChainEntry.MinFrame"/>; a <see cref="ChainEntry.MaxFrame"/> of 0 or less means it stays open until the state ends.
        /// </summary>
        private bool MatchesChainWindow(ChainEntry entry, ECommandType commandType)
        {
            if (entry.Command != commandType)
                return false;
            if (ExecDuration < entry.MinFrame)
                return false;
            return entry.MaxFrame <= 0 || ExecDuration <= entry.MaxFrame;
        }

        public virtual void ExitState()
        {

        }
    }
}
