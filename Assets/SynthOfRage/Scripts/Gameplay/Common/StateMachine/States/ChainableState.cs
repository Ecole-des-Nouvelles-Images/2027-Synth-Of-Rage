using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine.States
{
    /// <summary>
    /// A state that can chain into a follow-up and form a <b>combo</b>.<br/>
    /// While it runs, an incoming command switches to that next combo state if it arrives inside its input window (e.g. LightAttack into LightAttack2).
    /// </summary>
    /// <remarks>
    /// The possible follow-up states are authored as data on the state's <see cref="StateSO"/> data asset (see <see cref="IChainable"/>):<br/>
    /// The first <see cref="ChainEntry"/> whose command matches the incoming command and where the current frame (<see cref="BaseState.ExecDuration"/>) falls in the
    /// [<see cref="ChainEntry.MinFrame"/>, <see cref="ChainEntry.MaxFrame"/>] interval wins, and its target state is returned.
    /// </remarks>
    [Preserve]
    public class ChainableState : BaseState
    {
        public ChainableState(FSM context) : base(context) { }

        public override void EnterState()
        {
            Log.Info($"{GetType().Name} - EnterState executed");
        }

        /// <inheritdoc />
        public override bool TryChain(InputCommand command, out BaseState next)
        {
            next = null;

            if (StateData is not IChainable chainable || chainable.Chain == null)
                return false;

            foreach (ChainEntry entry in chainable.Chain.Entries)
            {
                if (!MatchesChainWindow(entry, command.Type))
                    continue;

                return entry.Next && Context.States.TryGetByData(entry.Next, out next);
            }

            return false;
        }

        /// <summary>
        /// True when <paramref name="entry"/> can trigger right now: <paramref name="commandType"/> is the command this branch
        /// listens for, and the current frame (<see cref="BaseState.ExecDuration"/>) falls inside the branch's input window.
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
    }
}
