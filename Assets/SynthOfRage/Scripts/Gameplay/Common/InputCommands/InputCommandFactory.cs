using SynthOfRage.Scripts.Gameplay.Common.InputCommands.Commands;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    public static class InputCommandFactory
    {
        public static InputCommand CreateMoveCommand() { return new MoveCommand(); }
        public static InputCommand CreateJumpCommand() { return new JumpCommand(); }
        public static InputCommand CreateDashCommand(){ return new DashCommand(); }
        public static InputCommand CreateSpecialCommand(){ return new SpecialCommand(); }
        public static InputCommand CreateLightAttackCommand(){ return new LightAttackCommand(); }
        public static InputCommand CreateHeavyAttackCommand(){ return new HeavyCommand(); }
    }
}