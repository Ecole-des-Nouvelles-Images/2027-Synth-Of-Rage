using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using SynthOfRage.Scripts.Gameplay.SO.Enemies;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Unit.Foes
{
    /// <summary>
    /// Base class for all enemy units.<br/>
    /// All the variants are obfuscated by the <see cref="EnemySO"/> structure.
    /// That leaves a single, generic object for them, code-wise.<br/>
    /// Command resolution is inherited from <see cref="UnitBase"/> (<see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand"/>: combo chaining,
    /// routed payloads via <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID"/>, then the direct command map) — override
    /// <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ProcessCommand"/> only to customize. Bosses select attack patterns by pushing commands with
    /// <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID"/> set (see <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommandFactory.InstantiateCustomCommand"/>).<br/>
    /// To reuse a shared state asset (e.g. <c>MoveStateSO</c>) with foe-specific behavior, override
    /// <see cref="UnitBase.CreateState"/>: <c>data is MoveStateSO ⇒ new FoeStateMove(fsm)</c>.
    /// </summary>
    public class Foe : UnitBase
    {
        /// <summary>Foes are data-only: every asset pairs with <see cref="GenericState"/>; any other SO type is unsupported (returns <c>null</c>, <see cref="FSM.Init"/> logs an error and skips the entry).</summary>
        public override BaseState CreateState(StateSO data, FSM fsm) => data switch
        {
            GenericStateSO => new GenericState(fsm),
            _ => null
        };
    }
}
