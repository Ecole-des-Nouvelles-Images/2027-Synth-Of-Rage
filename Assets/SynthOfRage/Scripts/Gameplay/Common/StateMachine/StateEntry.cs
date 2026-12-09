using System;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine
{
    /// <summary>
    /// Serializable entry mapping one state of this unit: its data asset, and the command that triggers it
    /// directly. <see cref="ECommandType.None"/> = not command-triggered: the state is still registered (and
    /// gets its data), but can only be reached through routing (combo chains, routed payloads).
    /// </summary>
    [Serializable]
    public class StateEntry
    {
        public StateSO Data;
        public ECommandType Command = ECommandType.None;
    }
}
