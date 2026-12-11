using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Pure data template for a state: phases/duration, cancellability, data-independence toggle, plus optional
    /// chain/route blocks (see <see cref="IChainable"/>/<see cref="IRoutable"/>).<br/>
    /// Which runtime behavior class an asset pairs with is decided by the owning unit
    /// (<c>UnitBase.CreateState</c>), so the same asset can be shared between unit types.
    /// </summary>
    public abstract class StateSO : ScriptableObject
    {
        [Tooltip("Data-independent state: phase/duration data stays unused (the state is open-ended), only behavior fields matter")]
        // Legacy serialized names still present in older assets — without these, those assets silently load as NOT dataless.
        [FormerlySerializedAs("_isIndependentFromData")]
        [FormerlySerializedAs("IsIndependentFromData")]
        [SerializeField] protected bool DatalessState;
        public bool BlankDatalessState => DatalessState;

        [Header("Behavior")]
        [Tooltip("State-level cancellability.\nPhased states: read-only in the inspector, auto-computed (checked iff at least one phase interval is Cancellable).\nOpen-ended states (dataless or no phase rows): editable, drives cancellability on every frame.")]
        [SerializeField] protected bool CanBeCancellable;

        /// <summary>
        /// Whether the phase sequence drives cancellability: false for dataless states and for states without any
        /// phase row — those are open-ended, so the authored <see cref="CanBeCancellable"/> flag is the only signal.
        /// </summary>
        private bool PhasesDriveCancellability => !DatalessState && StatePhases is { Phases: { Count: > 0 } };

        /// <summary>
        /// State-level cancellability, computed live: for phased states, true iff at least one phase interval is
        /// marked <see cref="FrameInterval.Cancellable"/> (<see cref="StatePhase.AnyCancellable"/>); for open-ended
        /// states (dataless or no phase rows), the serialized <see cref="CanBeCancellable"/> flag. The serialized field
        /// itself is only a display mirror for phased states (the custom editor syncs it) — use this property in code.
        /// </summary>
        public bool IsCancellable => PhasesDriveCancellability ? StatePhases.AnyCancellable : CanBeCancellable;

        [Tooltip("Cancel bar of this state, on the shared CommandPriority scale (Move 0, Jump/LightAttack 1, Dash 2, HeavyAttack 5, Special 10): an incoming command only preempts this state (when it is cancellable at the current frame) if the command's priority reaches this value.\nHigher = harder to cancel (e.g. heavy attacks, hit-stun). Forced states (FSM.ForceState) stay un-preemptable regardless of this value.")]
        [SerializeField] private int _cancelPriority;

        /// <summary>
        /// Cancel bar of this state: an incoming command only preempts the state (when cancellable at the current
        /// frame) if the command's priority reaches this value. Consumed by the FSM through
        /// <see cref="Common.StateMachine.BaseState.CancelPriority"/>.
        /// </summary>
        public int CancelPriority => _cancelPriority;

        [Header("State phases")]
        [SerializeField] protected StatePhase StatePhases;
        public StatePhase Phase => StatePhases;

        public int Duration => StatePhases?.FrameSpan ?? 0;

        /// <summary>
        /// Whether the state can be canceled by an incoming command at the given frame: the state-level
        /// <see cref="IsCancellable"/> must be on, AND the phase active at <paramref name="frame"/> must be marked
        /// cancellable (<see cref="FrameInterval.Cancellable"/>). Frames not covered by any phase (open-ended /
        /// data-independent states, or gaps between phases) fall back to the state-level flag alone.
        /// </summary>
        /// <param name="frame">The current frame index inside the state (the owning FSM's FrameClock count).</param>
        public bool IsCancellableAt(int frame) => IsCancellable && (StatePhases == null || !StatePhases.TryGetIntervalAt(frame, out FrameInterval interval) || interval.Cancellable);

        /// <summary>Editor validation: warn about chain/route entries pointing at no state asset.</summary>
        protected virtual void OnValidate()
        {
            void ValidateChainables()
            {
                if (this is not IChainable { Chain: not null } chainable) return;

                foreach (ChainEntry entry in chainable.Chain.Entries)
                {
                    if (!entry.Next)
                        Log.Warn($"{name}: chain entry ({entry.Command}) has no next state asset", this);
                }
            }
            void ValidateRoutables()
            {
                if (this is not IRoutable { Route: not null } routable) return;

                foreach (Variant variant in routable.Route.Variants)
                {
                    if (!variant.State)
                        Log.Warn($"{name}: route variant (id {variant.OutputID}) has no state asset", this);
                }
            }

            ValidateChainables();
            ValidateRoutables();
        }
    }
}
