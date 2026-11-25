using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    public abstract class InputCommand
    {
        public int Priority { get; protected set; } = 2;

        public abstract bool CanExecuteInState(BaseState runningState);

        public abstract BaseState GetTargetState();
    }
}
