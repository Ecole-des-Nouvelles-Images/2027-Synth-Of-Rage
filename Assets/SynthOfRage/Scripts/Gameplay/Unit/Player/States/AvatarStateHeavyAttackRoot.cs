using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    /// <summary>
    /// Root state for heavy attacks: besides combo chaining (inherited from <see cref="ChainableState"/>),
    /// resolves <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID"/> payloads through the <see cref="RouteTable"/> of its data asset
    /// (see <see cref="RoutedState.ResolveOutput"/>).
    /// </summary>
    [Preserve]
    public class AvatarStateHeavyAttackRoot : RoutedState
    {
        public AvatarStateHeavyAttackRoot(FSM context) : base(context) { }
    }
}
