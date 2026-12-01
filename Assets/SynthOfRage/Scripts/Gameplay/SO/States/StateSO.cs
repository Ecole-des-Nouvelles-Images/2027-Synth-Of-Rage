using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Base class for creating new states with different data.<br/>
    /// State behavior and functionalities are defined within their own C# class
    /// </summary>
    public class StateSO : ScriptableObject
    {
        [SerializeField] protected bool _isBlankState = false;
        public bool IsBlankState => _isBlankState;

        [Header("State phases")]
        [SerializeField] protected StatePhase _statePhases;
        public StatePhase Phase => _statePhases;

        [Header("Behavior")]
        [SerializeField] protected bool _isCancellable;
        public bool IsCancellable => _isCancellable;

        public int Duration => _statePhases.FrameSpan;
    }
}
