#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

using SynthOfRage.Scripts.Debug.FSMMonitor;
using SynthOfRage.Scripts.Debug.Performance;
using SynthOfRage.Scripts.Utilities;
using AvatarController = _Old.Gameplay.Unit.Player.AvatarController;

namespace SynthOfRage.Scripts.Debug.Console
{
    /// <summary>
    /// A static container of <see cref="DebugCommand"/> that will be available to the runtime debug console.
    /// </summary>
    /// <remarks>⚠️ Only relevant inside development build (requires <c>UNITY_INCLUDE_INSTRUMENTATION</c>).</remarks>
    /// <seealso cref="DebugController"/>
    public static partial class DebugCommandLibrary
    {
        [AutoStaticsCleanup]
        public static readonly List<DebugCommandBase> CmdList = new()
        {
            new DebugCommand(
                "quit",
                "Quit the application",
                "quit",
                _ => Utils.QuitGame()
            ),
            new DebugCommand(
                "restart",
                "Reload the current active scene.",
                "restart",
                _ => Utils.RestartLevel()
            ),
            new DebugCommand(
                "load",
                "Load any scene with the provided index.",
                "load <level_index>",
                args =>
                {
                    if (args.Length > 0 && int.TryParse(args[0], out int levelIndex))
                        Utils.LoadLevel(levelIndex);
                    else
                        UnityEngine.Debug.LogWarning("Usage: load <level_index>");
                }
            ),
            new DebugCommand(
                "debug-input",
                "Toggle the input event logging",
                "debug-input",
                args => AvatarController.ToggleInputEventsDebug()
            ),
            new DebugCommand(
                "perf-monitor",
                "Toggle the runtime performance monitor overlay (FPS & FixedUpdate frequency)",
                "perf-monitor",
                _ => PerformanceMonitor.Toggle()
            ),
            new DebugCommand(
                "fsm-monitor",
                "Toggle the FSM monitor panel (current state, frame progression, run history)",
                "fsm-monitor [avatar|foe <index>|off]",
                args => FSMMonitorPanel.HandleCommand(args)
            ),
            new DebugCommand(
                "set-property",
                "Directly assign any value to available properties",
                "set-property <object> <property> <value>",
                args => DebugUtils.SetProperty(args))
        };
    }
}

#endif
