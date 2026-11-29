using SynthOfRage.Scripts.Debug;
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
            Log.Info($"{GetType().Name} - EnterState executed");
        }

        public override void UpdateState()
        {
            Log.Info($"{GetType().Name} - UpdateState executed");
        }

        public override void ExitState()
        {
            Log.Info($"{GetType().Name} - ExitState executed");
        }
    }
}
