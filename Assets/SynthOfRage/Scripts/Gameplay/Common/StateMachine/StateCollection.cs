using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// <c>StateCollection</c> purpose is to generically encapsulate all states within a single object for all entities
    /// sharing an <see cref="FSM"/> and requiring a <c>StateCollection</c>.
    /// </summary>
    public class StateCollection
    {
        private readonly Dictionary<ECommandType, BaseState> _states;

        /// <summary>Construct a <c>StateCollection</c> from an existing collection</summary>
        /// <param name="existingCollection">An existing <see cref="Dictionary{TKey,TValue}"/>
        /// where <c>TValue</c> is a <see cref="BaseState"/> mapped to a <see cref="ECommandType"/> <c>TKey</c>.</param>
        public StateCollection(Dictionary<ECommandType, BaseState> existingCollection)
        {
            _states = existingCollection;
        }

        /// <summary>Construct a <c>StateCollection</c> manually.</summary>
        /// <param name="mappingList">A list of (<see cref="ECommandType"/>, <see cref="BaseState"/>) pair.</param>
        public StateCollection(List<(ECommandType cmdType, BaseState stateInstance)> mappingList)
        {
            _states = new Dictionary<ECommandType, BaseState>();

            foreach ((ECommandType cmdType, BaseState stateInstance) tuple in mappingList)
            {
                Add(tuple.cmdType, tuple.stateInstance);
            }
        }

        public void Add(ECommandType cmdType, BaseState state)
        {
            _states[cmdType] = state ?? throw new ArgumentNullException(nameof(state));
        }

        public bool Remove(ECommandType cmdType) => _states.Remove(cmdType);

        public bool Contains(ECommandType cmdType) => _states.ContainsKey(cmdType);

        /// <summary>Get a <see cref="BaseState"/> instance mapped for a specific <see cref="ECommandType"/> in a <see cref="Unit"/>'s <see cref="StateCollection"/>.</summary>
        /// <param name="cmdType">The type of the <see cref="InputCommand"/> to look for.</param>
        /// <returns>The <see cref="BaseState"/> instance mapped to the <see cref="ECommandType"/>.</returns>
        public BaseState GetByKey(ECommandType cmdType) => _states[cmdType];

        /// <summary>Find a specific <see cref="BaseState"/> instance in the <see cref="StateCollection"/> of a <see cref="Unit"/>.</summary>
        /// <typeparam name="TState">The type derived of the desired <see cref="BaseState"/> instance to get.</typeparam>
        /// <returns>The instance of the desired state if registered by the <see cref="Unit"/> and present in its <see cref="StateCollection"/>.
        ///  Generates an error and returns <c>null</c> otherwise.</returns>
        /// <remarks>⚠️ Warning: more expensive than <see cref="GetByKey"/>.</remarks>
        public BaseState GetByValue<TState>() where TState : BaseState
        {
            foreach (KeyValuePair<ECommandType, BaseState> pair in _states)
            {
                if (pair.Value.GetType() == typeof(TState))
                    return pair.Value;
            }

            Log.Error($"No {nameof(TState)} mapped in collection");
            return null;
        }

        public bool TryGet(ECommandType cmdType, out BaseState state) => _states.TryGetValue(cmdType, out state);
    }
}
