using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    [Preserve]
    public class AvatarStateLightAttackBase : BaseState
    {
        public AvatarStateLightAttackBase(FSM context) : base(context) {}

        public override void EnterState()
        {
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows
        }

        public override void ExitState()
        {
        }
    }
}
