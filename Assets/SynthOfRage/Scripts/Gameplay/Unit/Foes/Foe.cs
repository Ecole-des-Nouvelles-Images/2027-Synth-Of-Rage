using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.Enemies;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Unit.Foes
{
    /// <summary>
    /// Base class for every enemy unit: foe variants differ only by their <see cref="EnemySO"/> data,
    /// so a single class covers them all code-wise.<br/><br/>
    /// Command resolution is inherited from <see cref="UnitBase"/> (combo chaining → routed
    /// <see cref="InputCommand.OutputStateID"/> → direct command map → default behavior). <br/>
    /// Override <see cref="UnitBase.ProcessCommand"/> only to customize it.<br/><br/>
    /// Bosses pick an attack pattern by pushing a command with an <see cref="InputCommand.OutputStateID"/> set (see <see cref="InputCommandFactory.InstantiateCustomCommand"/>).<br/>
    /// </summary>
    /// <remarks>Foes have no concrete behavior classes yet: <see cref="CreateState"/> returns <c>null</c> for every
    /// asset, so <see cref="FSM.Init"/> logs an error and skips each entry (foes stay inert until they get their own states).</remarks>
    public class Foe : UnitBase
    {
        /// <summary>No concrete foe state exists yet — always <c>null</c> (<see cref="FSM.Init"/> logs an error and skips the entry).</summary>
        public override BaseState CreateState(StateSO data, FSM fsm) => null;
    }
}
