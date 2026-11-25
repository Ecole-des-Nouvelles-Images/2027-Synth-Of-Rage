using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    public class StatePhase
    {
        private Dictionary<EPhaseType, (int start,int end)> _phases;
        public Dictionary<EPhaseType, (int start,int end)> Phases => _phases;

        public EPhaseType GetCurrentPhase(int currentFrame)
        {
            foreach (KeyValuePair<EPhaseType, (int,int)> entry in Phases)
            {
                if (currentFrame >= entry.Value.Item1 && currentFrame <= entry.Value.Item2)
                {
                    return entry.Key;
                }
            }
            return EPhaseType.None;
        }
    }
}