namespace SynthOfRage.Scripts.Gameplay.Common
{
    /// <summary>
    /// The FSM's only time manager. One instance per <see cref="StateMachine.FSM"/>.<br/>
    /// Composite: <see cref="Count"/> is the live frame of the current state (reset on every state switch, aligned
    /// with <see cref="StateMachine.BaseState.ExecDuration"/> of the current state — live timing decisions read this),
    /// while <see cref="TotalCount"/> is the absolute frame count since the FSM started (never reset — deadlines and
    /// grace windows are measured against this). Per-state <c>ExecDuration</c> remains the historical record of how
    /// long each state ran; do not compute it from this clock.
    /// </summary>
    public class FrameClock
    {
        /// <summary>Absolute frame count of this clock instance; never reset.</summary>
        public int TotalCount { get; private set; }

        /// <summary>Frame count of the current state; reset on every state switch.</summary>
        public int Count { get; private set; }

        /// <summary>Progress both counters by 1.</summary>
        public void Tick()
        {
            Count++;
            TotalCount++;
        }

        /// <summary>Reset only the per-state <see cref="Count"/> (on state switch); <see cref="TotalCount"/> keeps running.</summary>
        public void ResetCount()
        {
            Count = 0;
        }
    }
}
