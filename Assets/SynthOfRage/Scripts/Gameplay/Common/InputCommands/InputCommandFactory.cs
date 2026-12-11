using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    /// <summary>
    /// An object solely responsible to instantiate <see cref="InputCommand"/>.
    /// </summary>
    public static class InputCommandFactory
    {
        public static InputCommand CreateMoveCommand()          => new(ECommandType.Move, 0);
        public static InputCommand CreateMoveCommand(Vector2 context) => new(ECommandType.Move, 0, context);
        public static InputCommand CreateJumpCommand()          => new(ECommandType.Jump, 1);
        public static InputCommand CreateDashCommand()          => new(ECommandType.Dash);
        public static InputCommand CreateLightAttackCommand()   => new(ECommandType.LightAttack, 1);
        public static InputCommand CreateHeavyAttackCommand()   => new(ECommandType.HeavyAttack, 5);
        public static InputCommand CreateSpecialCommand()       => new(ECommandType.Special, 10);

        public static InputCommand InstantiateCustomCommand(ECommandType type, int priority, bool hasMultipleOutput = false, int outputStateID = 0)
            => new InputCommand(type, priority, hasMultipleOutput, outputStateID);
    }
}