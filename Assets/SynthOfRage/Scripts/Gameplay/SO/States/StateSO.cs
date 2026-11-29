using SynthOfRage.Scripts.Gameplay.Common;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Base class for creating new states with different data.<br/>
    /// State behavior and functionalities are defined within their own C# class
    /// </summary>
    public class StateSO : ScriptableObject
    {
        [SerializeField] private int _stateID;
        public int StateID => _stateID;
        
        [SerializeField] private bool _isCancellable;
        public bool IsCancellable => _isCancellable;
        
        [SerializeField] private StatePhase _phase;
        public StatePhase Phase => _phase;

        /// <summary>
        /// ?!? Faire le calcul directement dans StatePhase ?
        /// </summary>
        [SerializeField] private int _duration;
        public int Duration => _duration;
    }
}