using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.Data
{
    /// <summary>Contract that lets <see cref="StateSO"/> assets expose combo chaining data to <see cref="StateMachine.BaseState.TryChain"/>.</summary>
    public interface IChainable
    {
        ComboTable Chain { get; }
    }

    /// <summary>One branch of a combo chain, exposed by <see cref="StateSO"/> assets.</summary>
    /// <remarks>
    /// While the owning state runs, receiving <see cref="Command"/> during a cancellable phase (see
    /// <see cref="StateSO.IsCancellableAt"/>) switches to <see cref="Next"/> — the input window is the state's
    /// phases, not per-entry frames. Multiple entries are allowed and forms different combo branches
    /// (e.g. <i>LAtkBase → LAtk2 via LightAttack</i> or <i>LAtkBase → HAtkB via HeavyAttack</i>).
    /// </remarks>
    [Serializable]
    public class ChainEntry
    {
        [Tooltip("Command that triggers this branch")]
        [SerializeField] private ECommandType _command = ECommandType.None;
        [Tooltip("State asset to chain into; may point back to the same asset for a repeatable attack")]
        [SerializeField] private StateSO _next;

        public ECommandType Command => _command;
        public StateSO Next => _next;
    }

    /// <summary>A list of <see cref="ChainEntry"/> branches, representing different combo outcomes for a given state.</summary>
    [Serializable]
    public class ComboTable
    {
        [SerializeField] private List<ChainEntry> _entries = new();

        [Tooltip("Combo grace: extra frames after the state's Duration during which chain inputs are still accepted while the FSM sits in its default state (e.g. Idle). 0 = no grace for this combo.")]
        [SerializeField] private int _graceFrames;

        public IReadOnlyList<ChainEntry> Entries => _entries;

        /// <summary>Combo grace in frames; 0 disables the grace window for this combo.</summary>
        public int GraceFrames => _graceFrames;

        /// <summary>
        /// Resolve a command to the chained target state: the first <see cref="ChainEntry"/> whose
        /// <see cref="ChainEntry.Command"/> matches wins, and its <see cref="ChainEntry.Next"/> asset is resolved
        /// to a live state instance through <paramref name="states"/>. False when no entry matches or the target
        /// asset is not registered.
        /// </summary>
        /// <remarks>Shared by live chaining (<see cref="BaseState.TryChain"/>) and combo grace (<see cref="FSM.TryGraceChain"/>).</remarks>
        public bool TryResolve(ECommandType commandType, StateCollection states, out BaseState next)
        {
            foreach (ChainEntry entry in _entries)
            {
                if (entry.Command != commandType)
                    continue;

                next = null;
                return entry.Next && states.TryGetByData(entry.Next, out next);
            }

            next = null;
            return false;
        }
    }
}
