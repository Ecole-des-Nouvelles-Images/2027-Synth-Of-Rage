using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    /// <summary>
    /// Represents a common "language" between <see cref="Unit"/> and their respective, generic <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see>.<br/>
    /// Players inputs and AIs decisions are converted in these <see cref="InputCommand"/> and they can be buffered.<br/>
    /// </summary>
    /// <remarks>Since they are <c>struct</c>, they can't be <c>null</c>, so use <see cref="Empty"/> property and take care to check them in further code.</remarks>
    public readonly struct InputCommand
    {
        /// <summary> Represent a fake <c>null</c> command. Use the <see cref="IsEmpty"/> property to check for them.</summary>
        public static InputCommand Empty => default;

        public InputCommand(ECommandType type, int priority = 2)
        {
            Type = type;
            Priority = priority;
            HasMultipleOutputs = false;
            OutputStateID = 0;
            Context = Vector2.zero;
        }

        public InputCommand(ECommandType type, int priority, Vector2 context)
        {
            Type = type;
            Priority = priority;
            HasMultipleOutputs = false;
            OutputStateID = 0;
            Context = context;
        }

        public InputCommand(ECommandType type, int priority, bool hasMultipleOutputs, int outputStateID)
        {
            Type = type;
            Priority = priority;
            HasMultipleOutputs = hasMultipleOutputs;
            OutputStateID = outputStateID;
            Context = Vector2.zero;
        }

        /// <summary>
        /// Optional command payload. Move uses it to carry the directional input sampled
        /// by AvatarController; other command types currently leave it at zero.
        /// </summary>
        public readonly Vector2 Context;

        /// <summary>Tell if the current <see cref="InputCommand"/> is default constructed and can be considered alike <c>null</c>.</summary>
        public bool IsEmpty => Type == ECommandType.None;

        /// <summary>The action type desired by the <see cref="Unit"/>, to be interpreted by their <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see>.</summary>
        public readonly ECommandType Type;

        /// <summary>Importance hierarchy between commands, on the shared <see cref="CommandPriority"/> scale.<br/>
        /// Two consumers: <see cref="InputBuffer"/> arbitration (a stronger buffered command can't be displaced by
        /// a weaker incoming one) and the FSM cancel bar (<c>command.Priority &gt;= state.CancelPriority</c>, see
        /// <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM"/>), which is what lets inputs override each
        /// other and create <i>cancels</i> on <see cref="SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar">Avatar</see>.
        /// Note: <see cref="Empty"/> has Priority 0 — an empty command means "no input", never a real preemption.</summary>
        public readonly int Priority;

        /// <summary>Can this command results in multiples possible execution states ?</summary>
        /// <example>Can a <see cref="ECommandType.LightAttack"/> lead to different attack states ? (<c>PatternState1</c>, <c>PatternState2</c>, ...)</example>
        public readonly bool HasMultipleOutputs;

        /// <summary>
        /// A simple identifier that should help <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see>
        /// decide the state to executed when the command <see cref="HasMultipleOutputs"/>.
        /// </summary>
        /// <example>
        /// <see cref="ECommandType.LightAttack"/> can lead to a <c>BossLightAttackPatternA</c> state if <c> OutputStateID = 1</c>
        /// or to a <c>BossLightAttackPatternB</c> state if <c> OutputStateID = 2</c>, and so on.
        /// </example>
        public readonly int OutputStateID;
    }
}