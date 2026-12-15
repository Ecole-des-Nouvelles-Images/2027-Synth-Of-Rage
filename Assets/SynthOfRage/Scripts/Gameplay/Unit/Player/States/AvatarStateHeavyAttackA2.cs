using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    [Preserve]
    public class AvatarStateHeavyAttackA2 : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("HeavyAttack2");

        public AvatarStateHeavyAttackA2(FSM fsm) : base(fsm) {}

        public override void EnterState()
        {
            FSM.Context.AvatarHurtbox.Damage = ((AttackMeleeStateSO)StateData).Damage;
            FSM.Context.Animator.Play(_animatorActiveState);
        }

        // public override void UpdateState()
        // {
        //     base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows
        // }

        public override void ExitState()
        {
        }
    }
}