using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit;
using UnityEngine.Assertions;

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
using SynthOfRage.Scripts.Debug.FSMMonitor;
#endif

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// Finite state machine driving a <see cref="UnitBase"/>: every <see cref="FixedUpdate"/> is one logical
    /// frame (see <see cref="FrameClock"/>) that consumes one buffered input command and runs the matching state.<br/>
    /// Per frame, the resolved target state either replaces <see cref="CurrentState"/> right away (when the current
    /// state is cancellable at this frame and the incoming command's priority reaches the current state's
    /// <see cref="BaseState.CancelPriority"/>) or only once it is over; timed states end on their own and fall back to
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

        /// <summary>Whether <see cref="CurrentState"/> was entered through a bypass (<see cref="ForceState(BaseState)"/>): forced states are un-preemptable — no buffered command can cancel them, regardless of their <see cref="SO.States.StateSO.CancelPriority"/>.</summary>
        private bool _currentStateForced;

        /// <summary>The chainable state that last completed naturally into <see cref="DefaultState"/>, while its combo grace window runs. Null when no grace is active.</summary>
        private BaseState _graceSource;

        /// <summary><see cref="FrameClock.TotalCount"/> deadline of the current combo grace window.</summary>
        private int _graceUntilFrame;

        #endregion

        #region Initialization

        /// <summary>
        /// Build the state machine from the unit's <see cref="UnitBase.StateEntries"/> and start it on the
        /// <see cref="ECommandType.Idle"/> entry; entries with a command also become directly command-triggerable.
        /// </summary>
        /// <param name="context">The <see cref="UnitBase"/> this FSM runs alongside.</param>
        /// <param name="entries">One data asset per state, plus the optional command that triggers it directly.</param>
        /// <remarks>Entries without a data asset are skipped (warning); without an <see cref="ECommandType.Idle"/> entry the FSM stays halted.</remarks>
        public void Init(UnitBase context, IReadOnlyList<StateEntry> entries)
        {
            Context = context;
            States = new StateCollection();

            SetupStatesFromData(context, entries);

            ValidateRouting();

            if (!States.TryGet(ECommandType.Idle, out BaseState idle))
            {
                Log.Error($"{context.name}: no state entry mapped to {ECommandType.Idle}, the FSM cannot run");
                return;
            }

            DefaultState = idle;
            CurrentState = idle;
            SetRunning(true);
        }

        private void SetupStatesFromData(UnitBase context, IReadOnlyList<StateEntry> entries)
        {
            foreach (StateEntry entry in entries)
            {
                if (!entry.Data)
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

                if (States.TryGetByData(entry.Data, out BaseState duplicate))
                    Log.Warn($"{context.name}: duplicate state asset '{entry.Data.name}' (already bound to {duplicate.GetType().Name}); chain/route data lookups resolve to the last registration");

                States.Add(state);

                if (entry.Command == ECommandType.None)
                    continue;

                if (States.TryGet(entry.Command, out BaseState existing))
                    Log.Warn($"{context.name}: duplicate command {entry.Command} ({existing.GetType().Name} overwritten by {state.GetType().Name})");

                States.MapCommand(entry.Command, state);
            }
        }

        /// <summary>
        /// One-time validation of the routing data, run once every state is registered:
        /// <list type="bullet">
        /// <item><b>P2</b>: every combo-chain entry and route-table variant/fallback must point at a state asset
        /// registered on this unit — otherwise <see cref="BaseState.TryChain"/>/<see cref="BaseState.ResolveOutput"/>
        /// silently fail and the combo/route is dead.</item>
        /// <item><b>P4</b>: an attack state with routing enabled but no usable variant cannot resolve payload commands
        /// (<see cref="InputCommand.HasMultipleOutputs"/>), which then resolve to the state itself.</item>
        /// <item><b>P4 (soft-lock)</b>: a state that is open-ended (<see cref="StateSO.Duration"/> 0) AND not cancellable
        /// can never be interrupted by an incoming command — only <see cref="ForceState(BaseState)"/> can exit it.</item>
        /// </list>
        /// </summary>
        private void ValidateRouting()
        {
            foreach (BaseState state in States.All)
            {
                StateSO data = state.StateData;
                if (!data)
                    continue;

                if (data is IChainable { Chain: not null } chainable)
                {
                    foreach (ChainEntry entry in chainable.Chain.Entries)
                    {
                        if (!entry.Next)
                            Log.Warn($"{Context.name}: '{data.name}' chain entry ({entry.Command}) has no target asset");
                        else if (!States.TryGetByData(entry.Next, out _))
                            Log.Warn($"{Context.name}: '{data.name}' chain target '{entry.Next.name}' ({entry.Command}) is not registered on this unit");
                    }

                    if (chainable.Chain.GraceFrames > 0 && chainable.Chain.Entries.Count == 0)
                        Log.Warn($"{Context.name}: '{data.name}' has a combo grace of {chainable.Chain.GraceFrames} frames but no chain entries — the grace window is dead");
                }

                if (data is IRoutable { Route: not null } routable)
                {
                    foreach (Variant variant in routable.Route.Variants)
                    {
                        if (!variant.State)
                            Log.Warn($"{Context.name}: '{data.name}' route variant (id {variant.OutputID}) has no target asset");
                        else if (!States.TryGetByData(variant.State, out _))
                            Log.Warn($"{Context.name}: '{data.name}' route target '{variant.State.name}' (id {variant.OutputID}) is not registered on this unit");
                    }

                    if (routable.Route.Fallback && !States.TryGetByData(routable.Route.Fallback, out _))
                        Log.Warn($"{Context.name}: '{data.name}' route fallback '{routable.Route.Fallback.name}' is not registered on this unit");
                }

                if (data is AttackStateSO { Routable: true, HasRoute: false })
                    Log.Warn($"{Context.name}: attack state '{data.name}' has routing enabled but an empty route table; payload commands (HasMultipleOutputs) resolve to the state itself");

                // TODO: airborne states (Jump, air attacks) are intentionally open-ended + non-cancellable: air attacks can
                // extend air time, so no fixed Duration fits, and landing exits via ForceState. Revisit/remove this
                // warning once the air-time design is settled.
                if (data.Duration <= 0 && !data.IsCancellable)
                    Log.Warn($"{Context.name}: state '{data.name}' ({state.GetType().Name}) is open-ended (Duration 0) and not cancellable — no command can interrupt it (soft-lock; only ForceState can exit)");
            }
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

            // Age the input buffer once per logical frame: a stacked command expires BufferLifetime frames
            // after the input, even while it is consumed and re-buffered frame after frame (see SwitchOrHold).
            InputBuffer.ManageLifecycle();

            InputCommand command = InputBuffer.Consume();
            BaseState target = ResolveTargetState(command);
            if (target == CurrentState)
                UpdateCurrentState();
            else
                SwitchOrHold(target, command);
        }

        /// <summary>Resolve a consumed command to the state it asks for.<br/>A null resolution means "no command": stay in <see cref="CurrentState"/>.</summary>
        private BaseState ResolveTargetState(InputCommand command)
        {
            return Context.ProcessCommand(command) ?? CurrentState;
        }

        /// <summary>Update <see cref="CurrentState"/> for one frame; once its duration is reached, fall back to <see cref="DefaultState"/>.</summary>
        private void UpdateCurrentState()
        {
            CurrentState.UpdateState();

            if (IsOver(CurrentState))
                EndState();
        }

        /// <summary>Switch to <paramref name="target"/> if the current state yields to it, otherwise keep updating the current state (the incoming command is re-buffered and waits).</summary>
        private void SwitchOrHold(BaseState target, InputCommand command)
        {
            if (CanCancelCurrentState(command))
                SwitchState(target, cancelledByInput: true); // Input cancel: skip the remaining frames (e.g. recovery)
            else if (IsOver(CurrentState))
                SwitchState(target, cancelledByInput: false); // State already over: the queued command takes the slot
            else
            {
                // Not cancellable and not over: the command cannot act this frame — re-buffer it (without
                // restarting its lifetime) so it takes the slot once the current state is over or cancellable.
                InputBuffer.Restack(command);
                CurrentState.UpdateState();
            }
        }

        /// <summary>
        /// Whether the current state can be interrupted by <paramref name="command"/> right now: the state must not be
        /// forced (bypassed), must be cancellable at this frame, not over, AND the incoming command's priority must
        /// reach the current state's own <see cref="BaseState.CancelPriority"/> (from its <see cref="SO.States.StateSO"/>).
        /// A low-priority command (e.g. a held Move, priority 0) never preempts a higher-bar state (e.g. an attack):
        /// it is re-buffered and takes the slot once the current state is over.
        /// </summary>
        private bool CanCancelCurrentState(InputCommand command) =>
            CurrentState.StateData
            && !_currentStateForced
            && CurrentState.StateData.IsCancellableAt(FrameClock.Count)
            && !IsOver(CurrentState)
            // An empty command (nothing buffered) resolves to the DefaultState, i.e. "revert to idle", not a real
            // preemption: it bypasses the priority bar ONLY for open-ended states (Duration 0 never IsOver, so this
            // is their sole way back to the default state). For a timed state it must not pass the bar — otherwise a
            // phased state with CancelPriority 0 would auto-cancel on its cancellable frames with no input at all.
            && (command.IsEmpty
                ? CurrentState.StateData.Duration <= 0
                : command.Priority >= CurrentState.CancelPriority);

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
        /// <param name="bypassed">Whether an external <see cref="ForceState(BaseState)"/> forced this switch (bypass), regardless of cancellability; the entered state stays un-preemptable until it ends (see <see cref="CanCancelCurrentState"/>).</param>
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
            _currentStateForced = bypassed;
            FrameClock.ResetCount();
            CurrentState.ResetExecDuration();
            CurrentState.EnterState();

            UpdateComboGrace(previous, newActiveState, cancelledByInput, bypassed);
        }

        /// <summary>
        /// Arm the combo grace window when a chainable state completes naturally into the <see cref="DefaultState"/>
        /// (so idle logic/animation runs while the tolerance counts down); clear it on any other switch.
        /// Cancelled (input) or bypassed (forced, e.g. hitstun) exits never arm grace — the combo is dead.
        /// </summary>
        private void UpdateComboGrace(BaseState previous, BaseState newActiveState, bool cancelledByInput, bool bypassed)
        {
            // TODO (future feature, "combo survives movement"): currently any switch away from the default state
            // clears the grace. The considered variant is to keep the window alive through non-chainable intermediate
            // states (e.g. Move) and let a chain input preempt regardless of the current state's cancel bar via a
            // dedicated grace-bypass flag — never by touching CommandPriority. Note this is a resolution concern
            // (ResolveCommand order), not only a priority one: the grace check must stay before the direct command map.
            if (!cancelledByInput
                && !bypassed
                && newActiveState == DefaultState
                && IsOver(previous)
                && Context.ComboGraceEnabled
                && previous.StateData is IChainable { Chain: not null } chainable
                && chainable.Chain.GraceFrames > 0)
            {
                _graceSource = previous;
                _graceUntilFrame = FrameClock.TotalCount + chainable.Chain.GraceFrames;
            }
            else
            {
                _graceSource = null;
            }
        }

        /// <summary>
        /// Combo grace: while within the grace window of the last naturally-completed chainable state, resolve a
        /// command through that state's chain table — even though the FSM now sits in another state (typically the
        /// default) — so a slightly late chain input continues the combo instead of restarting it.
        /// </summary>
        /// <returns>True when <paramref name="command"/> chains to <paramref name="next"/> within the grace window.</returns>
        public bool TryGraceChain(InputCommand command, out BaseState next)
        {
            next = null;

            if (!Context.ComboGraceEnabled || _graceSource == null)
                return false;

            if (FrameClock.TotalCount > _graceUntilFrame)
            {
                _graceSource = null; // grace expired
                return false;
            }

            return _graceSource.StateData is IChainable { Chain: not null } chainable
                && chainable.Chain.TryResolve(command.Type, States, out next);
        }

        /// <summary>End the current (timed-out) state and fall back to <see cref="DefaultState"/>.</summary>
        private void EndState()
        {
            SwitchState(DefaultState, cancelledByInput: false);
        }

        /// <summary>
        /// Return to the default state using the normal input priority.
        /// Unlike <see cref="ForceState(BaseState)"/>, this does not lock the default state
        /// behind the maximum priority reserved for external forced interruptions.
        /// </summary>
        public void ReturnToDefaultState()
        {
            Assert.IsNotNull(DefaultState);

            if (!IsRunning || CurrentState == DefaultState)
                return;

            // TODO: Watch old parameter "enteringPriority" that seems obsolete but still present
            SwitchState(DefaultState, cancelledByInput: false);
        }

        /// <summary>
        /// Force an immediate switch to <paramref name="state"/>, bypassing the cancellability check:
        /// for external interrupts (e.g. a HitStun signal from a collider) that must halt the FSM right away.
        /// Recorded as <see cref="EStateEndCause.Bypass"/> by the debug monitor.
        /// </summary>
        public void ForceState(BaseState state)
        {
            if (state == null)
                return;

            if (!IsRunning || state == CurrentState)
                return;

            // Forced states are marked as bypassed: no buffered command can preempt them, regardless of priority (see CanCancelCurrentState).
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
