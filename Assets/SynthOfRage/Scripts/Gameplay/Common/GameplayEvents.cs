using System;

namespace SynthOfRage.Scripts.Gameplay.Common
{
    public static class GameplayEvents
    {
        public static Action OnPlayerDeath;
        public static Action OnGameOver;
        public static Action OnCombatStart;
        public static Action OnCombatEnd;
    }
}