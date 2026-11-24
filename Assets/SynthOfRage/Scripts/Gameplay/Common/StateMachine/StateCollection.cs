using System;
using System.Collections.Generic;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// <c>StateCollection</c> purpose is to generically encapsulate all states within a single object for all entities
    /// sharing an <see cref="FSM"/> and requiring a <c>StateCollection</c>.
    /// </summary>
    public class StateCollection
    {
        private readonly Dictionary<Type, BaseState> _states = new();

        public void Add<T>(T state) where T : BaseState => _states[typeof(T)] = state;
        public bool Remove<T>() where T : BaseState => _states.Remove(typeof(T));
        public bool Contains<T>() where T : BaseState => _states.ContainsKey(typeof(T));
        public T Get<T>() where T : BaseState => (T) _states[typeof(T)];

        public bool TryGet<T>(out T state) where T : BaseState
        {
            state = null;
            return _states.TryGetValue(typeof(T), out var s) && (state = s as T) != null;
        }
    }
}
