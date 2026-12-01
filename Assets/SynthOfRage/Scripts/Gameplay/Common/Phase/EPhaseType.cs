using System;

namespace SynthOfRage.Scripts.Gameplay.Common.Phase
{
    [Serializable]
    public enum EPhaseType
    {
        None = 0,
        Standby,
        Windup,
        Active,
        Recover
    }
}
