using System;
using SynthOfRage.Scripts.Utilities;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Managers
{
    /// <summary>
    /// This object sole role is to keep track of the passing frames for advanced timing management in animations.
    /// It also statically hold and manage frame rate data to maintain 60 FPS for all the underlying gameplay logic.
    /// </summary>
    public partial class FrameClock
    {
        [AutoStaticsCleanup]
        public static float FixedTimestep = Time.fixedDeltaTime;

        /// <summary>The frame count of the current clock instance.</summary>
        public int Count { get; private set; } = 0;

        /// <summary>Progress the clock instance's <see cref="Count"/> by 1.</summary>
        public void Tick()
        {
            Count++;
        }

        /// <summary>Discard the clock instance's current count and reset it to 0.</summary>
        public void ResetCount()
        {
            Count = 0;
        }
    }
}
