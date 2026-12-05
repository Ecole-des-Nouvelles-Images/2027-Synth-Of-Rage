#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System.Collections.Generic;

using Unity.Scripting.LifecycleManagement;
using UnityEngine.UIElements;

using SynthOfRage.Scripts.Debug.UI;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Renders the rolling history of finished state runs (recorded by <see cref="FSMDebugMonitor"/>)
    /// into the <c>fsm-history-list</c> element. Rebuilds only when the history actually changed.
    /// </summary>
    public static partial class FSMHistoryView
    {
        [AutoStaticsCleanup] private static int _lastCount = -1;

        /// <summary>Force a rebuild on the next <see cref="RenderIfChanged"/> (e.g. after a target switch).</summary>
        public static void Reset() => _lastCount = -1;

        public static void RenderIfChanged()
        {
            IReadOnlyList<FSMDebugMonitor.RunRecord> history = FSMDebugMonitor.History;
            if (history.Count == _lastCount) return;

            _lastCount = history.Count;

            VisualElement list = DebugUI.Get<VisualElement>("fsm-history-list");
            if (list == null) return;

            list.Clear();
            foreach (FSMDebugMonitor.RunRecord record in history)
                list.Add(new Label(Format(record)));
        }

        private static string Format(FSMDebugMonitor.RunRecord record)
        {
            string expected = record.ExpectedFrames > 0 ? record.ExpectedFrames.ToString() : "∞";
            return $"{record.UnitName}/{record.StateName}: {record.ActualFrames}/{expected}f — {record.Cause}";
        }
    }
}

#endif
