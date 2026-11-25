using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands.Commands
{
    public class MoveCommand : InputCommand
    {
        public MoveCommand()
        {
            Priority = 0;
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
