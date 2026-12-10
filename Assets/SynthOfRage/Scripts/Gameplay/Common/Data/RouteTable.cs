using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.Data
{
    /// <summary>Contract that lets <see cref="StateSO"/> assets expose an output route table to <see cref="RoutedState.ResolveOutput"/>.</summary>
    public interface IRoutable
    {
        RouteTable Route { get; }
    }

    /// <summary>
    /// Represents one routed variant: a possible target state when a <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand">InputCommand</see>
    /// have multiple outputs.
    /// </summary>
    /// <example>A boss that have mutliple attack patterns on the same <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.ECommandType.LightAttack">ECommandType.LightAttack</see> command.</example>

    [Serializable]
    public class Variant
    {
        [Tooltip("Id selecting this variant: must match the OutputStateID carried by the incoming command (InputCommand.HasMultipleOutputs). Keep ids unique within the same route table")]
        [SerializeField] private int _outputID;
        [Tooltip("State asset to run when this variant is selected by the command payload")]
        [SerializeField] private StateSO _state;

        public int OutputID => _outputID;
        public StateSO State => _state;
    }

    /// <summary>A serialized data block for listing available "routes" available from a <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand">InputCommand</see></summary>
    /// <example>
    /// <list type="number">
    /// <item><term><c>OutputStateID = 1</c> → gives "pattern state A"</term></item>
    /// <item><term><c>OutputStateID = 2</c> → gives "pattern state B"</term></item>
    /// <item><term>...</term></item>
    /// <item><term>default: <see cref="_fallback"/></term></item>
    /// </list>
    /// </example>
    /// <remarks>Use <see cref="_fallback"/> when no variant matches. Read by <see cref="RoutedState.ResolveOutput">RoutedState.ResolveOutput</see>.</remarks>
    [Serializable]
    public class RouteTable
    {
        [Tooltip("One entry per possible output: add a variant for each OutputStateID the command can carry, each pointing to its target state asset")]
        [SerializeField] private List<Variant> _variants = new();
        [Tooltip("State used when no variant matches the requested output id; leave empty to stay on the root state itself")]
        [SerializeField] private StateSO _fallback;

        public IReadOnlyList<Variant> Variants => _variants;

        /// <summary>State used when no variant matches the requested output id; <c>null</c> = stay on the root state itself.</summary>
        public StateSO Fallback => _fallback;

        public StateSO Resolve(int outputId)
        {
            foreach (Variant variant in _variants)
                if (variant.OutputID == outputId)
                    return variant.State;

            return _fallback;
        }
    }
}
