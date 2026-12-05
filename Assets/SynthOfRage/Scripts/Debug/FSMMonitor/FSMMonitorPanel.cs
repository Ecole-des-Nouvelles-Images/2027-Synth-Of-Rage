#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System;
using System.Collections.Generic;

using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;

using SynthOfRage.Scripts.Debug.UI;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Unit;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Thin orchestrator of the <c>panel-fsm</c> UTK panel, driven by the <c>fsm-monitor</c> console command.<br/>
    /// Responsibilities are split out: targets (<see cref="IMonitorTarget"/>), the display snapshot
    /// (<see cref="FSMMonitorView"/>), the run history (<see cref="FSMHistoryView"/>).<br/>
    /// Everything in this file is compiled only in dev/instrumented builds.
    /// </summary>
    public static partial class FSMMonitorPanel
    {
        private const string Usage = "fsm-monitor [avatar|foe <index>|off]";

        [AutoStaticsCleanup] private static bool _visible;
        [AutoStaticsCleanup] private static IMonitorTarget _target;
        [AutoStaticsCleanup] private static bool _subscribed;

        /// <summary>Command argument router: first token (lowercased) → action. No switch needed.</summary>
        /// <remarks>
        /// Initializer must use Add-form <c>{ key, value }</c>, NOT indexer-form <c>[key] = value</c>:
        /// the <c>[AutoStaticsCleanup]</c> generator re-emits each element as an <c>Add(...)</c> call and
        /// produces invalid code (<c>Add([key] = value)</c>) for indexer-form elements.
        /// </remarks>
        [AutoStaticsCleanup] private static readonly Dictionary<string, Action<string[]>> _argActions = new()
        {
            { "off", _ => Hide() },
            { "avatar", _ => SelectAndShow(new AvatarTarget()) },
            { "foe", args => SelectAndShow(new FoeTarget(ParseFoeIndex(args))) },
        };

        private static IMonitorTarget Target => _target ??= new AvatarTarget();

        /// <summary>Handle the <c>fsm-monitor</c> command arguments: none = toggle (avatar), <c>avatar</c>, <c>foe &lt;index&gt;</c>, <c>off</c>.</summary>
        public static void HandleCommand(string[] args)
        {
            EnsureSubscribed();

            if (args == null || args.Length == 0)
            {
                Toggle();
                return;
            }

            if (!_argActions.TryGetValue(args[0].ToLowerInvariant(), out Action<string[]> action))
            {
                Log.Warn($"Usage: {Usage}");
                return;
            }

            action(args);
        }

        public static void Show()
        {
            _visible = true;
            FSMHistoryView.Reset();
            DebugUI.SetPanelVisible(DebugUI.FsmPanel, true);
            Refresh();
        }

        public static void Hide()
        {
            _visible = false;
            DebugUI.SetPanelVisible(DebugUI.FsmPanel, false);
        }

        /// <summary>Push the current FSM state into the panel. Called every frame through <see cref="DebugUIUpdater"/>; no-op while hidden.</summary>
        public static void Refresh()
        {
            if (!_visible || !DebugUI.IsInitialized) return;

            Render(BuildView());
            FSMHistoryView.RenderIfChanged();
        }

        private static void EnsureSubscribed()
        {
            if (_subscribed) return;

            // The panel refreshes itself every frame through the DebugUIUpdater once first used.
            _subscribed = true;
            DebugUIUpdater.OnUpdate += Refresh;
        }

        private static void Toggle()
        {
            if (_visible) Hide();
            else Show();
        }

        private static void SelectAndShow(IMonitorTarget target)
        {
            _target = target;
            Show();
        }

        private static int ParseFoeIndex(string[] args)
            => args.Length > 1 && int.TryParse(args[1], out int i) ? Mathf.Max(0, i) : 0;

        private static FSMMonitorView BuildView()
        {
            UnitBase unit = Target.Resolve();
            if (!unit)
                return FSMMonitorView.Idle($"Target: no {Target.Describe()} in scene", "State: -");

            string targetText = $"Target: {Target.Describe()} ({unit.name})";

            FSM fsm = unit.FSM;
            if (fsm == null || !fsm.IsRunning || fsm.CurrentState == null)
                return FSMMonitorView.Idle(targetText, "State: FSM not running");

            return FSMMonitorView.For(fsm, targetText);
        }

        /// <summary>The single render path: writes every label unconditionally from the view snapshot.</summary>
        private static void Render(FSMMonitorView view)
        {
            DebugUI.SetText("fsm-target", view.Target);
            DebugUI.SetText("fsm-state", view.State);
            DebugUI.SetText("fsm-frame", view.Frame);
            DebugUI.SetText("fsm-phase", view.Phase);
            DebugUI.SetText("fsm-flags", view.Flags);
            SetProgress(view.Progress01, view.Overrun);
        }

        private static void SetProgress(float ratio01, bool overrun)
        {
            VisualElement fill = DebugUI.Get<VisualElement>("fsm-progress-fill");
            if (fill == null) return;

            fill.style.width = Length.Percent(ratio01 * 100f);
            fill.EnableInClassList("bad", overrun);
        }
    }
}

#endif
