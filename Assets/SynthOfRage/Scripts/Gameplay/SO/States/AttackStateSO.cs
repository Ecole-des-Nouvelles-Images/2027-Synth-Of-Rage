using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEngine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using UnityEngine.Serialization;

// TODO: Refactor
namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Base SO for attack states: shared damage plus two optional, toggleable data blocks — <see cref="_chain"/>
    /// (combo chaining) and <see cref="_route"/> (payload routing for root attacks). Each block is gated by a bool
    /// (<see cref="_chainable"/>, <see cref="_routeable"/>): when off, the matching property returns null, the fields
    /// are hidden in the inspector via <see cref="ShowIfAttribute"/> and the behavior is disabled for every consumer.
    /// <see cref="HasRoute"/> tells whether an enabled route table with at least one variant is present; the owning
    /// unit's factory (<c>UnitBase.CreateState</c>) picks the behavior class from it — <see cref="RoutedState"/> when routing
    /// (resolves <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID"/> payloads, e.g. boss patterns),
    /// otherwise a plain <see cref="ChainableState"/>.
    /// </summary>
    public class AttackStateSO : GenericStateSO, IChainable, IRoutable
    {
        [Header("Base properties")]
        [SerializeField] private int _damage;
        public int Damage => _damage;

        [FormerlySerializedAs("_hasChain")]
        [Header("Combo chain (optional)")]
        [Tooltip("Enable combo chaining for this state.\nUncheck to hide the chain data and disable chaining")]
        [SerializeField] private bool _chainable = true;

        [ShowIf(nameof(_chainable))]
        [SerializeField] private ComboChainData _chain;
        public ComboChainData Chain => _chainable ? _chain : null;
        
        public bool Chainable => _chainable;

        [FormerlySerializedAs("_hasRoute")]
        [Header("Output routing (optional)")]
        [Tooltip("Enable output routing for this state.\nUncheck to hide the route table and disable routing")]
        [SerializeField] private bool _routeable = true;

        [ShowIf(nameof(_routeable))]
        [SerializeField] private RouteTable _route;
        public RouteTable Route => _routeable ? _route : null;

        /// <summary>Whether the route block is enabled at all (regardless of the table's content).</summary>
        public bool Routeable => _routeable;

        /// <summary>Whether an enabled route table with at least one variant is present (drives RoutedState vs ChainableState in the unit's factory).</summary>
        public bool HasRoute => Route != null && Route.Variants.Count > 0;
    }
}