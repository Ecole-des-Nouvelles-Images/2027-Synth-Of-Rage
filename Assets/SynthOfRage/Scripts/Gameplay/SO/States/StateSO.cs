using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Pure data template for a state: phases/duration, cancellability, blank toggle, plus optional
    /// chain/route blocks (see <see cref="IChainable"/>/<see cref="IRoutable"/>).<br/>
    /// Which runtime behavior class an asset pairs with is decided by the owning unit
    /// (<c>UnitBase.CreateState</c>), so the same asset can be shared between unit types.
    /// </summary>
    public abstract class StateSO : ScriptableObject
    {
        [FormerlySerializedAs("_isBlankState")]
        [SerializeField] protected bool BlankState;
        public bool IsBlankState => BlankState;

        [FormerlySerializedAs("_statePhases")]
        [Header("State phases")]
        [SerializeField] protected StatePhase StatePhases;
        public StatePhase Phase => StatePhases;

        [FormerlySerializedAs("_isCancellable")]
        [Header("Behavior")]
        [SerializeField] protected bool CanBeCancellable;
        public bool IsCancellable => CanBeCancellable;

        public int Duration => StatePhases?.FrameSpan ?? 0;

        /// <summary>
        /// Whether the state can be canceled by an incoming command at the given frame.<br/>
        /// Currently, state-level (<see cref="IsCancellable"/>). The intended extension is per-phase
        /// cancellability: a state would be cancellable during a phase only if that phase is marked cancellable.
        /// </summary>
        /// <param name="frame">The current frame index inside the state (the owning FSM's FrameClock count).</param>
        /// <remarks>ℹ️ TODO: Implement cancellable behavior <b>per phases</b> instead of globally</remarks>
        public bool IsCancellableAt(int frame) => CanBeCancellable;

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
