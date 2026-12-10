using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.Data
{
    /// <summary>Contract that lets <see cref="StateSO"/> assets expose combo chaining data to <see cref="ChainableState.TryChain"/>.</summary>
    public interface IChainable
    {
        ComboChainData Chain { get; }
    }

    /// <summary>One branch of a combo chain, exposed by <see cref="StateSO"/> assets.</summary>
    /// <remarks>
    /// While the owning state runs, receiving a <see cref="Command"/> within the [<see cref="MinFrame"/> ; <see cref="MaxFrame"/>] interval switches to
    /// <see cref="Next"/>. Multiple entries are allowed and forms different combo branches (e.g. <i>LAtkBase → LAtk2 via LightAttack</i> or <i>LAtkBase → HAtkB via HeavyAttack</i>).
    /// </remarks>
    [Serializable]
    public class ChainEntry
    {
        [Tooltip("Command that triggers this branch")]
        [SerializeField] private ECommandType _command = ECommandType.None;
        [Tooltip("First frame (ExecDuration) at which the chain input is accepted; 0 = immediately on entry")]
        [SerializeField] private int _minFrame;
        [Tooltip("Last frame at which the chain input is accepted; <= 0 = until the state ends")]
        [SerializeField] private int _maxFrame;
        [Tooltip("State asset to chain into; may point back to the same asset for a repeatable attack")]
        [SerializeField] private StateSO _next;

        public ECommandType Command => _command;
        public int MinFrame => _minFrame;
        public int MaxFrame => _maxFrame;
        public StateSO Next => _next;
    }

    /// <summary>Combo chain table of a state: a list of <see cref="ChainEntry"/> branches.</summary>
    [Serializable]
    public class ComboChainData
    {
        [SerializeField] private List<ChainEntry> _entries = new();

        public IReadOnlyList<ChainEntry> Entries => _entries;
    }
}
