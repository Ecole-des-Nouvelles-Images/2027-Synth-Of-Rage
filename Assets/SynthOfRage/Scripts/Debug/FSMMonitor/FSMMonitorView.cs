#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.Phase;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Immutable snapshot of everything the <c>panel-fsm</c> monitor displays.<br/>
    /// Built by small pure functions (<see cref="Idle"/>, <see cref="For"/>), then rendered by a single
    /// branch-free <see cref="FSMMonitorPanel.Render"/> path in <see cref="FSMMonitorPanel"/> — no conditional label writes.
    /// </summary>
    public readonly struct FSMMonitorView
    {
        public readonly string Target;
        public readonly string State;
        public readonly string Frame;
        public readonly string Phase;
        public readonly string Flags;
        public readonly float Progress01;
        public readonly bool Overrun;

        public FSMMonitorView(string target, string state, string frame, string phase, string flags, float progress01, bool overrun)
        {
            Target = target;
            State = state;
            Frame = frame;
            Phase = phase;
            Flags = flags;
            Progress01 = progress01;
            Overrun = overrun;
        }

        /// <summary>The placeholder content shown when there is no live data (no unit, FSM not running).</summary>
        public static FSMMonitorView Idle(string target, string state)
            => new(target, state, "Frame: -", "Phase: -", "", 0f, false);

        /// <summary>
        /// Display name of a state for the monitor: the data asset name when one is assigned (e.g.
        /// "AvatarStateAttackLightComboA1" — attack/routed states all share the ChainableState/RoutedState behavior
        /// classes, so the class name alone would be ambiguous); otherwise just the class name.
        /// </summary>
        public static string DisplayNameOf(BaseState state)
            => state.StateData ? state.StateData.name : state.GetType().Name;

        /// <summary>Snapshot of a running FSM's current state.</summary>
        public static FSMMonitorView For(FSM fsm, string target)
        {
            BaseState state = fsm.CurrentState;
            int frame = fsm.FrameClock.Count;
            int expected = state.StateData ? state.StateData.Duration : 0;

            return new FSMMonitorView(
                target,
                $"State: {DisplayNameOf(state)}",
                FormatFrame(frame, state.ExecDuration, expected),
                $"Phase: {CurrentPhaseOf(state, frame)}",
                FormatFlags(state, frame),
                ProgressOf(frame, expected),
                expected > 0 && frame > expected);
        }

        private static string FormatFrame(int frame, int exec, int expected)
            => expected > 0
                ? $"Frame {frame} / {expected} (exec {exec})"
                : $"Frame {frame} / open-ended (exec {exec})";

        private static EPhaseType CurrentPhaseOf(BaseState state, int frame)
            => state.StateData ? state.StateData.Phase.GetCurrentPhase(frame) : EPhaseType.None;

        private static string FormatFlags(BaseState state, int frame)
            => state.StateData
                ? $"cancellable: {state.StateData.IsCancellableAt(frame)} · data-independent: {state.StateData.BlankDatalessState}"
                : "no StateSO assigned";

        private static float ProgressOf(int frame, int expected)
            => expected > 0 ? Mathf.Clamp01(frame / (float)expected) : 0f;
    }
}

#endif
