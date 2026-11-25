using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands.Commands
{
    public class LightAttackCommand : InputCommand
    {
        public LightAttackCommand()
        {
            Priority = 1;
        }

        public override bool CanExecuteInState(BaseState runningState)
        {
            throw new System.NotImplementedException();
        }

        public override BaseState GetTargetState()
        {
            throw new System.NotImplementedException();
        }
    }
}
