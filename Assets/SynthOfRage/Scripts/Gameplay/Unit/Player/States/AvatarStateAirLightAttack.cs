using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    [Preserve]
    public class AvatarStateAirLightAttack : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("AerianLightAttack");

        public AvatarStateAirLightAttack(FSM fsm) : base(fsm) {}

        public override void EnterState()
        {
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
