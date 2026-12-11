#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System;

using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SynthOfRage.Scripts.Debug.UI
{
    /// <summary>
    /// Hidden driver created alongside the <c>DebugUIRoot</c> GameObject: forwards every frame's <see cref="Update"/>
    /// to <see cref="OnUpdate"/> subscribers (e.g. the FSM monitor panel), so panels can refresh without
    /// any per-frame method on scene components.
    /// </summary>
    public sealed partial class DebugUIUpdater : MonoBehaviour
    {
        [AutoStaticsCleanup] public static Action OnUpdate;

        private void Update()
        {
            OnUpdate?.Invoke();
        }
    }
}

#endif
