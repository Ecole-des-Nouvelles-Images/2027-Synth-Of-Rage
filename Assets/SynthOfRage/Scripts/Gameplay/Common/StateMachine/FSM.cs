using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit;

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
using SynthOfRage.Scripts.Debug.FSMMonitor;
#endif

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// Finite state machine driving a <see cref="UnitBase"/>: every <see cref="FixedUpdate"/> is one logical
    /// frame (see <see cref="FrameClock"/>) that consumes one buffered input command and runs the matching state.<br/>
    /// Per frame, the resolved target state either replaces <see cref="CurrentState"/> right away (when the current
    /// state is cancellable) or only once it is over; timed states end on their own and fall back to
    /// <see cref="DefaultState"/>.
    /// </summary>
    public class FSM : MonoBehaviour
    {
        #region Properties

        public FrameClock FrameClock { get; private set; } = new();

        /// <summary>The unit this FSM runs alongside and reads input commands from.</summary>
        public UnitBase Context { get; private set; }

        /// <summary>All registered states of the unit, with command and data-asset lookups (see <see cref="StateCollection"/>).</summary>
        public StateCollection States { get; private set; }
        public BaseState CurrentState { get; private set; }
        public BaseState DefaultState { get; private set; }

        public bool IsRunning => _isRunning;

        private InputBuffer InputBuffer => Context.InputBuffer;
        private bool _isRunning;

        #endregion

        #region Initialization

        /// <summary>
        /// Build the state machine from the unit's <see cref="UnitBase.StateEntries"/> and start it on the
        /// <see cref="ECommandType.Idle"/> entry; entries with a command also become directly command-triggerable.
        /// </summary>
        /// <param name="context">The <see cref="UnitBase"/> this FSM runs alongside.</param>
        /// <param name="entries">One data asset per state, plus the optional command that triggers it directly.</param>
        /// <remarks>Entries without a data asset are skipped (warning); without an <see cref="ECommandType.Idle"/> entry the FSM stays halted.</remarks>
        public void Init(UnitBase context, IReadOnlyList<UnitBase.StateEntry> entries)
        {
            Context = context;
            States = new StateCollection();

            foreach (UnitBase.StateEntry entry in entries)
            {
                if (entry.Data == null)
                {
                    Log.Error($"{context.name}: state entry (Command={entry.Command}) has no data asset, skipped");
                    continue;
                }

                BaseState state = Context.CreateState(entry.Data, this);
                if (state == null)
                {
                    Log.Error($"{context.name}: no behavior class mapped for state asset '{entry.Data.name}' ({entry.Data.GetType().Name}), skipped");
                    continue;
                }

                state.StateData = entry.Data;
                States.Add(state);

                if (entry.Command == ECommandType.None)
                    continue;

                if (States.TryGet(entry.Command, out BaseState existing))
                    Log.Warn($"{context.name}: duplicate command {entry.Command} ({existing.GetType().Name} overwritten by {state.GetType().Name})");

                States.MapCommand(entry.Command, state);
            }

            if (!States.TryGet(ECommandType.Idle, out BaseState idle))
            {
                Log.Error($"{context.name}: no state entry mapped to {ECommandType.Idle}, the FSM cannot run");
                return;
            }

            DefaultState = idle;
            CurrentState = idle;
            SetRunning(true);
        }

        private void SetRunning(bool value)
        {
            if (!value)
                Log.Info(_isRunning
                    ? $"{Context.GetType().Name}'s FSM has been halted"
                    : $"{Context.GetType().Name}'s FSM is not running");

            _isRunning = value;
        }

        #endregion

        #region Exec Loop

        private void Awake()
        {
            _isRunning = false;
        }

        protected void FixedUpdate()
        {
            if (!IsRunning)
                return;

            FrameClock.Tick();

            BaseState target = ResolveTargetState();
            if (target == CurrentState)
                UpdateCurrentState();
            else
                SwitchOrHold(target);
        }

        /// <summary>Consume one buffered command and resolve it to the state it asks for.<br/>A null resolution means "no command": stay in <see cref="CurrentState"/>.</summary>
        private BaseState ResolveTargetState()
        {
            InputCommand command = InputBuffer.Consume();
            return Context.ProcessCommand(command) ?? CurrentState;
        }

        /// <summary>Update <see cref="CurrentState"/> for one frame; once its duration is reached, fall back to <see cref="DefaultState"/>.</summary>
        private void UpdateCurrentState()
        {
            CurrentState.UpdateState();

            if (IsOver(CurrentState))
                EndState();
        }

        /// <summary>Switch to <paramref name="target"/> if the current state yields to it, otherwise keep updating the current state (the incoming command waits).</summary>
        private void SwitchOrHold(BaseState target)
        {
            if (CanCancelCurrentState())
                SwitchState(target, cancelledByInput: true); // Input cancel: skip the remaining frames (e.g. recovery)
            else if (IsOver(CurrentState))
                SwitchState(target, cancelledByInput: false); // State already over: the queued command takes the slot
            else
                CurrentState.UpdateState(); // Not cancellable and not over: the incoming command is ignored this frame
        }

        /// <summary>Whether the current state can be interrupted by a new command right now (cancellable at this frame and not over).</summary>
        private bool CanCancelCurrentState() =>
            CurrentState.StateData
            && CurrentState.StateData.IsCancellableAt(FrameClock.Count)
            && !IsOver(CurrentState);

        #endregion

        #region State helpers

        /// <summary>
        /// Whether the state reached the end of its declared duration (<see cref="SO.States.StateSO.Duration"/>).<br/>
        /// Open-ended states (duration 0, e.g. blank states) are never over: they run until a switch ends them.
        /// </summary>
        private static bool IsOver(BaseState state) => state.StateData && state.StateData.Duration > 0 && state.ExecDuration >= state.StateData.Duration;

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Only consumed by FSMDebugMonitor
        /// <summary>
        /// How a finished state's run ended: <see cref="EStateEndCause.Overrun"/> when it ran past its declared
        /// duration (it was not cancellable, so updates kept coming while incoming commands were ignored),
        /// otherwise <see cref="EStateEndCause.Completed"/>.
        /// </summary>
        private static EStateEndCause VerdictOf(BaseState state) => state.ExecDuration > state.StateData.Duration ? EStateEndCause.Overrun : EStateEndCause.Completed;
#endif

        #endregion

        #region Transitions

        /// <summary>
        /// Leave <see cref="CurrentState"/> and enter <paramref name="newActiveState"/>: exit the old state,
        /// record the transition for the debug monitor, reset both frame counters
        /// (<see cref="FrameClock"/> and the state's <see cref="BaseState.ExecDuration"/>), then enter the new state.
        /// </summary>
        /// <param name="newActiveState">The state to enter.</param>
        /// <param name="cancelledByInput">Whether an incoming command forced this switch (input cancel) rather than the state ending on its own.</param>
        /// <param name="bypassed">Whether an external <see cref="ForceState(BaseState)"/> forced this switch (bypass), regardless of cancellability.</param>
        private void SwitchState(BaseState newActiveState, bool cancelledByInput, bool bypassed = false)
        {
            BaseState previous = CurrentState;
            previous.ExitState();

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            EStateEndCause cause = bypassed ? EStateEndCause.Bypass
                : cancelledByInput ? EStateEndCause.Cancelled
                : VerdictOf(previous);
            FSMDebugMonitor.RecordStateExit(this, previous, cause);
#endif

            CurrentState = newActiveState;
            FrameClock.ResetCount();
            CurrentState.ResetExecDuration();
            CurrentState.EnterState();
        }

        /// <summary>End the current (timed-out) state and fall back to <see cref="DefaultState"/>.</summary>
        private void EndState()
        {
            SwitchState(DefaultState, cancelledByInput: false);
        }

        /// <summary>
        /// Force an immediate switch to <paramref name="state"/>, bypassing the cancellability check:
        /// for external interrupts (e.g. a HitStun signal from a collider) that must halt the FSM right away.
        /// Recorded as <see cref="EStateEndCause.Bypass"/> by the debug monitor.
        /// </summary>
        public void ForceState(BaseState state)
        {
            if (!IsRunning || state == null || state == CurrentState)
                return;

            SwitchState(state, cancelledByInput: false, bypassed: true);
        }

        /// <summary>Force the state bound to <paramref name="data"/>, if registered (see <see cref="StateCollection.TryGetByData"/>).</summary>
        public void ForceState(StateSO data)
        {
            if (data != null && States.TryGetByData(data, out BaseState state))
                ForceState(state);
            else
                Log.Warn($"{Context.name}: ForceState requested for unregistered state asset '{(data ? data.name : "null")}'");
        }

        #endregion
    }
}
