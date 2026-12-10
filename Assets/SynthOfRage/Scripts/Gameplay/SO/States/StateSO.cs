using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using SynthOfRage.Scripts.Utilities.Attributes;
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
        [SerializeField] protected bool DatalessState;
        public bool BlankDatalessState => DatalessState;

        [Header("Behavior")]
        [SerializeField] [ReadOnly] protected bool CanBeCancellable;
        public bool IsCancellable => CanBeCancellable;

        [Header("State phases")]
        [SerializeField] protected StatePhase StatePhases;
        public StatePhase Phase => StatePhases;

        public int Duration => StatePhases?.FrameSpan ?? 0;

        /// <summary>
        /// Whether the state can be canceled by an incoming command at the given frame: the state-level
        /// <see cref="IsCancellable"/> must be on, AND the phase active at <paramref name="frame"/> must be marked
        /// cancellable (<see cref="FrameInterval.Cancellable"/>). Frames not covered by any phase (open-ended /
        /// data-independent states) fall back to the state-level flag alone.
        /// </summary>
        /// <param name="frame">The current frame index inside the state (the owning FSM's FrameClock count).</param>
        public bool IsCancellableAt(int frame)
            => CanBeCancellable
               && (StatePhases == null
                   || !StatePhases.TryGetIntervalAt(frame, out FrameInterval interval)
                   || interval.Cancellable);

        /// <summary>Editor validation: warn about chain/route entries pointing at no state asset.</summary>
        protected virtual void OnValidate()
        {
            if (this is IChainable { Chain: not null } chainable)
                foreach (ChainEntry entry in chainable.Chain.Entries)
                    if (!entry.Next)
                        Log.Warn($"{name}: chain entry ({entry.Command}) has no next state asset", this);

            if (this is not IRoutable { Route: not null } routable) return;

            foreach (Variant variant in routable.Route.Variants)
                if (!variant.State)
                    Log.Warn($"{name}: route variant (id {variant.OutputID}) has no state asset", this);
        }
    }
}
