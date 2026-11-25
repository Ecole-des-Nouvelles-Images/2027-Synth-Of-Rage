using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands.Commands
{
    public class HeavyCommand : InputCommand
    {
        public HeavyCommand()
        {
            Priority = 5;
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
