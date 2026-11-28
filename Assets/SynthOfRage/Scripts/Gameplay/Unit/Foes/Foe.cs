using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.Enemies;

namespace SynthOfRage.Scripts.Gameplay.Unit.Foes
{
    /// <summary>
    /// Base class for all enemy units.<br/>
    /// All the variants are obfuscated by the <see cref="EnemySO"/> structure.
    /// That leaves a single, generic object for them, code-wise.
    /// </summary>
    public class Foe : UnitBase
    {
        public override BaseState ProcessCommand(InputCommand command)
        {
            throw new System.NotImplementedException();
        }
    }
}
