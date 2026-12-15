using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    [Preserve]
    public class AvatarStateHeavyAttackBaseA : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("HeavyAttack1");

        public AvatarStateHeavyAttackBaseA(FSM fsm) : base(fsm) {}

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
