using System;

using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Player.States;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    /// <summary>
    /// The main class that represents the player.
    /// Act as a hub or context for all other required components and gameplay logic
    /// </summary>
    [RequireComponent(typeof(AvatarController))]
    public class Avatar : UnitBase
    {
        // protected override void Awake()
        // {
        //     base.Awake();
        // }

        protected override void Start()
        {
            base.Start();

            if (FSM == null)
                throw new Exception("FSM is not recovered by Avatar");

            // The whole moveset (states + data assets + command mapping) is declared in the inspector
            // State entries; FSM.Init asks the unit (CreateState) which behavior class pairs with each StateSO.
            FSM.Init(this, StateEntries);
        }

        /// <summary>
        /// Pair each state asset with the Avatar's behavior class. Every SO type is mapped explicitly;
        /// an unmapped type returns <c>null</c> (<see cref="FSM.Init"/> logs an error and skips the entry).
        /// (Foes can reuse the same assets with their own mapping.)
        /// </summary>
        public override BaseState CreateState(StateSO data, FSM fsm) => data switch
        {
            IdleStateSO => new AvatarStateIdle(fsm),
            HitStunStateSO => new AvatarStateHitStun(fsm),
            SpecialStateSO => new AvatarStateSpecial(fsm),
            MoveStateSO => new AvatarStateMove(fsm),
            JumpStateSO => new AvatarStateJump(fsm),
            DashStateSO => new AvatarStateDash(fsm),
            AttackStateSO { HasRoute: true } => new RoutedState(fsm),
            AttackStateSO => new ChainableState(fsm),
            GenericStateSO => new GenericState(fsm),
            _ => null
        };

        // protected override void Update()
        // {
        //     base.Update();
        // }
    }
}
