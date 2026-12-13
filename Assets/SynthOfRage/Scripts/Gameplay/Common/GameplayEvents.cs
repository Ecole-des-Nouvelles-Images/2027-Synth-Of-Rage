using System;
using Unity.Scripting.LifecycleManagement;

namespace SynthOfRage.Scripts.Gameplay.Common
{
    [AutoStaticsCleanup]
    public static partial class GameplayEvents
    {
        [AutoStaticsCleanup] public static Action OnPlayerDeath;
        public static Action OnGameOver;
        [AutoStaticsCleanup] public static Action OnCombatStart;
        [AutoStaticsCleanup] public static Action OnCombatEnd;
    }
}
