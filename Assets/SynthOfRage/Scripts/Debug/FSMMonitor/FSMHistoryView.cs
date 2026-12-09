#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System.Collections.Generic;

using Unity.Scripting.LifecycleManagement;
using UnityEngine.UIElements;

using SynthOfRage.Scripts.Debug.UI;

namespace SynthOfRage.Scripts.Debug.FSMMonitor
{
    /// <summary>
    /// Renders the rolling history of finished state runs (recorded by <see cref="FSMDebugMonitor"/>)
    /// into the <c>fsm-history-list</c> element. Rebuilds only when <see cref="FSMDebugMonitor.Version"/>
    /// changed (the rolling list's Count alone can't signal updates once it is full).
    /// The newest record (index 0) gets a '→' selector and the bold <c>history-latest</c> style;
    /// every record is colored by its end cause (<c>history-completed</c>/<c>history-cancelled</c>/<c>history-overrun</c>/<c>history-bypass</c>).
    /// </summary>
    public static partial class FSMHistoryView
    {
        [AutoStaticsCleanup] private static int _lastVersion = -1;

        /// <summary>Force a rebuild on the next <see cref="RenderIfChanged"/> (e.g. after a target switch).</summary>
        public static void Reset() => _lastVersion = -1;

        public static void RenderIfChanged()
        {
            if (FSMDebugMonitor.Version == _lastVersion) return;

            _lastVersion = FSMDebugMonitor.Version;

            VisualElement list = DebugUI.Get<VisualElement>("fsm-history-list");
            if (list == null) return;

            list.Clear();
            IReadOnlyList<FSMDebugMonitor.RunRecord> history = FSMDebugMonitor.History;
            for (int i = 0; i < history.Count; i++)
            {
                FSMDebugMonitor.RunRecord record = history[i];
                Label label = new((i == 0 ? "→ " : "   ") + Format(record));
                label.EnableInClassList("history-latest", i == 0);
                label.EnableInClassList(CauseClass(record.Cause), true);
                list.Add(label);
            }
        }

        /// <summary>One line per record: <c>&lt;StateName&gt;: &lt;EndStatus&gt; (&lt;exec&gt;/&lt;expected&gt;f)</c> — no unit prefix, no behavior-class suffix, frames at the end of the line.</summary>
        private static string Format(FSMDebugMonitor.RunRecord record)
        {
            string expected = record.ExpectedFrames > 0 ? record.ExpectedFrames.ToString() : "∞";
            return $"{record.StateName}: {record.Cause} ({record.ActualFrames}/{expected}f)";
        }

        private static string CauseClass(EStateEndCause cause) => cause switch
        {
            EStateEndCause.Completed => "history-completed",
            EStateEndCause.Cancelled => "history-cancelled",
            EStateEndCause.Overrun => "history-overrun",
            _ => "history-bypass",
        };
    }
}

#endif
