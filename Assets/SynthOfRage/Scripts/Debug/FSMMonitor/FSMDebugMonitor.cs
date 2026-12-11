#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System.Collections.Generic;

using Unity.Scripting.LifecycleManagement;

using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Debug-only recorder of state runs, fed by <see cref="FSM"/> at every state switch (the call is
    /// wrapped in a preprocessor guard, so this whole class only exists in dev/instrumented builds).<br/>
    /// Keeps a rolling history of the last <see cref="HistoryCapacity"/> runs, newest first,
    /// consumed by the <c>fsm-monitor</c> UTK panel.
    /// </summary>
    public static partial class FSMDebugMonitor
    {
        public const int HistoryCapacity = 8;

        /// <summary>A finished state run: which state, how many frames it actually took vs its declared <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO"/> duration, and why it ended.</summary>
        public readonly struct RunRecord
        {
            public readonly string UnitName;
            public readonly string StateName;
            public readonly int ActualFrames;
            public readonly int ExpectedFrames;
            public readonly EStateEndCause Cause;

            public RunRecord(string unitName, string stateName, int actualFrames, int expectedFrames, EStateEndCause cause)
            {
                UnitName = unitName;
                StateName = stateName;
                ActualFrames = actualFrames;
                ExpectedFrames = expectedFrames;
                Cause = cause;
            }
        }

        [AutoStaticsCleanup] private static readonly List<RunRecord> _history = new();
        [AutoStaticsCleanup] private static int _version;

        /// <summary>Rolling history of finished state runs, newest first.</summary>
        public static IReadOnlyList<RunRecord> History => _history;

        /// <summary>Monotonic version of <see cref="History"/>, incremented on every record and on <see cref="Clear"/>. Consumers rebuild on version change — once the rolling list is full, its Count no longer changes, so Count alone can't signal updates.</summary>
        public static int Version => _version;

        /// <summary>Record the exit of a state. Called by <see cref="FSM.SwitchState"/> (guarded) before the counter reset.</summary>
        public static void RecordStateExit(FSM fsm, BaseState state, EStateEndCause cause)
        {
            if (state == null) return;

            int actual = state.ExecDuration;
            int expected = state.StateData != null ? state.StateData.Duration : 0;

            _history.Insert(0, new RunRecord(
                fsm.Context != null ? fsm.Context.GetType().Name : "?",
                FSMMonitorView.DisplayNameOf(state),
                actual,
                expected,
                cause));

            if (_history.Count > HistoryCapacity)
                _history.RemoveAt(_history.Count - 1);

            _version++;
        }

        public static void Clear()
        {
            _history.Clear();
            _version++;
        }
    }
}

#endif
