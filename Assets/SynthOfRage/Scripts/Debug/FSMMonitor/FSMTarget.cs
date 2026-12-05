#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System;

using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Unit;
using SynthOfRage.Scripts.Gameplay.Unit.Foes;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Contract that lets inheritors act as a monitor target for the <c>fsm-monitor</c> panel:
    /// resolve the watched <see cref="UnitBase"/> in the scene and describe it in the panel header.
    /// (Strategy pattern: the panel never branches on "avatar vs foe" anymore.)
    /// </summary>
    public interface IMonitorTarget
    {
        /// <summary>The currently watched unit, or <c>null</c> when none matches.</summary>
        UnitBase Resolve();

        /// <summary>Short label used in the panel (e.g. "Avatar", "Foe #0").</summary>
        string Describe();
    }

    /// <summary>The player (player 1).</summary>
    public sealed class AvatarTarget : IMonitorTarget
    {
        public UnitBase Resolve() => UnityEngine.Object.FindAnyObjectByType<Avatar>();

        public string Describe() => "Avatar";
    }

    /// <summary>A foe picked by index, sorted by name so the index stays stable across frames.</summary>
    public sealed class FoeTarget : IMonitorTarget
    {
        private readonly int _index;

        public FoeTarget(int index)
        {
            _index = Mathf.Max(0, index);
        }

        public UnitBase Resolve()
        {
            Foe[] foes = UnityEngine.Object.FindObjectsByType<Foe>();
            Array.Sort(foes, (a, b) => string.CompareOrdinal(a.name, b.name));
            return _index < foes.Length ? foes[_index] : null;
        }

        public string Describe() => $"Foe #{_index}";
    }
}

#endif
