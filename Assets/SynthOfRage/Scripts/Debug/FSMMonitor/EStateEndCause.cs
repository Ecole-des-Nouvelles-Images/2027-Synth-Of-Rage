using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Only consumed by FSMDebugMonitor

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>Why a <see cref="BaseState"/> run ended (completed its declared duration, cut short by a cancel, overran it, or forced externally via <c>FSM.ForceState</c>).</summary>
    public enum EStateEndCause
    {
        Completed,
        Cancelled,
        Overrun,
        Bypass
    }
}

#endif
