using System;
using System.Collections.Generic;

using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// All states of a <see cref="UnitBase"/>'s <see cref="FSM"/>, indexed three ways:
    /// <list type="bullet">
    /// <item><see cref="_all"/>: every registered state instance, in registration order.</item>
    /// <item><see cref="_byCommand"/>: only the states directly triggerable by a command (inspector entries whose Command != None).</item>
    /// <item><see cref="_byData"/>: StateSO asset → state instance, used to resolve chained/routed target assets.</item>
    /// </list>
    /// </summary>
    /// <remarks>All lookups are Try-pattern (no exceptions).</remarks>
    public class StateCollection
    {
        private readonly List<BaseState> _all = new();
        private readonly Dictionary<ECommandType, BaseState> _byCommand = new();
        private readonly Dictionary<StateSO, BaseState> _byData = new();

        /// <summary>Every registered state instance, in registration order.</summary>
        public IReadOnlyList<BaseState> All => _all;

        /// <summary>Register a state instance. If it already carries <see cref="BaseState.StateData"/>, also index it by data asset.</summary>
        public void Add(BaseState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));

            _all.Add(state);
            if (state.StateData != null)
                _byData[state.StateData] = state;
        }

        /// <summary>Map a command to a state instance (directly triggerable).<br/>
        /// Overwrites any previous mapping for the command.</summary>
        public void MapCommand(ECommandType cmdType, BaseState state)
        {
            _byCommand[cmdType] = state ?? throw new ArgumentNullException(nameof(state));
        }

        /// <summary>Get the state directly mapped to a command, if any.</summary>
        public bool TryGet(ECommandType cmdType, out BaseState state) => _byCommand.TryGetValue(cmdType, out state);

        /// <summary>Get the state instance bound to a data asset, if any (used for chained/routed targets).</summary>
        public bool TryGetByData(StateSO data, out BaseState state) => _byData.TryGetValue(data, out state);

        /// <summary>Find the first registered state of type <typeparamref name="TState"/>, if any.</summary>
        public bool TryGet<TState>(out TState state) where TState : BaseState
        {
            foreach (BaseState candidate in _all)
            {
                if (candidate is TState match)
                {
                    state = match;
                    return true;
                }
            }

            state = null;
            return false;
        }
    }
}
