using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEngine;
using UnityEngine.Serialization;

// TODO: Refactor
namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Base SO for common attack states.<br/>
    /// Attacks share 2 toggleable data blocks: <see cref="ComboTable">_chain</see> for combo chaining and
    /// <see cref="RouteTable">_route</see> for routing among multiple possible states<br/>
    /// </summary>
    public class AttackStateSO : GenericStateSO, IChainable, IRoutable
    {
        [Header("Base properties")]
        [Tooltip("Which concrete behavior class the owning unit's factory (UnitBase.CreateState) pairs with this asset.\nGeneric = none mapped: the factory returns null and FSM.Init skips the entry with an error.")]
        [SerializeField] private EAttackBehavior _behavior = EAttackBehavior.Generic;
        [SerializeField] private int _damage;

        [Header("Combo chain (optional)")]
        [Tooltip("Enable combo chaining for this state.\nUncheck to hide the chain data and disable chaining")]
        [SerializeField] private bool _chainable = true;
        [ShowIf(nameof(_chainable))]
        [SerializeField] private ComboTable _chain;

        [Header("Output routing (optional)")]
        [Tooltip("Enable output routing for this state.\nUncheck to hide the route table and disable routing")]
        [SerializeField] private bool _routable = true;
        [ShowIf(nameof(_routable))]
        [SerializeField] private RouteTable _route;

        public EAttackBehavior Behavior => _behavior;
        public int Damage => _damage;

        public bool Chainable => _chainable;
        public ComboTable Chain => _chainable ? _chain : null;

        public bool Routable => _routable;
        public RouteTable Route => _routable ? _route : null;

        /// <summary>Whether an enabled route table with at least one variant is present. Routing is data-driven
        /// (<see cref="Common.StateMachine.BaseState.ResolveOutput"/> reads it from any state bound to this asset),
        /// so it never constrains which concrete behavior class the unit's factory instantiates.</summary>
        public bool HasRoute => Route != null && Route.Variants.Count > 0;
    }
}
