using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    /// <summary>
    /// The single command-priority scale of the game, as named constants.<br/>
    /// The same scale is what <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO"/>'s
    /// <c>_cancelPriority</c> cancel bars are expressed in: <c>FSM.CanCancelCurrentState</c> lets a command
    /// preempt a cancellable state iff <c>command.Priority &gt;= state.CancelPriority</c>. Keep both sides on this
    /// scale — e.g. a state with bar <see cref="HeavyAttack"/> can only be feinted by HeavyAttack/Special commands.
    /// </summary>
    public static class CommandPriority
    {
        public const int Move = 0;
        public const int Jump = 1;
        public const int LightAttack = 1;
        public const int Dash = 2;
        public const int HeavyAttack = 5;
        public const int Special = 10;
    }

    /// <summary>
    /// An object solely responsible to instantiate <see cref="InputCommand"/>.
    /// </summary>
    public static class InputCommandFactory
    {
        public static InputCommand CreateMoveCommand()          => new(ECommandType.Move, CommandPriority.Move);
        public static InputCommand CreateMoveCommand(Vector2 context) => new(ECommandType.Move, CommandPriority.Move, context);
        public static InputCommand CreateJumpCommand()          => new(ECommandType.Jump, CommandPriority.Jump);
        public static InputCommand CreateDashCommand()          => new(ECommandType.Dash, CommandPriority.Dash); // explicit: was relying on the ctor default (2)
        public static InputCommand CreateLightAttackCommand()   => new(ECommandType.LightAttack, CommandPriority.LightAttack);
        public static InputCommand CreateHeavyAttackCommand()   => new(ECommandType.HeavyAttack, CommandPriority.HeavyAttack);
        public static InputCommand CreateSpecialCommand()       => new(ECommandType.Special, CommandPriority.Special);

        public static InputCommand InstantiateCustomCommand(ECommandType type, int priority, bool hasMultipleOutput = false, int outputStateID = 0)
            => new InputCommand(type, priority, hasMultipleOutput, outputStateID);
    }
}