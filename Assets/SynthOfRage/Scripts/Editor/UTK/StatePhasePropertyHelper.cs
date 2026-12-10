#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.UTK
{
    /// <summary>
    /// Static helpers over <see cref="SerializedProperty"/> only, shared by the StateSO inspector pieces
    /// (<c>StateSOInspectorBuilder</c>, <c>StatePhaseTimelineElement</c>, <c>FrameIntervalPropertyDrawer</c>):
    /// every read and write goes through serialized rows — no reflection walk of <c>propertyPath</c>, no managed
    /// dictionary access.<br/>
    /// Rows the runtime dictionary would ignore (key <see cref="EPhaseType.None"/> or duplicate key, detected by a
    /// manual scan of <c>key.intValue</c>) are skipped by <see cref="EntriesSortedByStart"/>,
    /// <see cref="FrameSpan"/> and <see cref="AnyRowCancellable"/>, so such a row never paints a timeline region nor
    /// corrupts the span; the autofill is growth-gated through <see cref="AutofillRowCount"/> so manually authored
    /// None/duplicate keys stay untouched.<br/>
    /// </summary>
    /// <remarks>⚠️ Editor-only: the whole file is guarded by <c>#if UNITY_EDITOR</c>.</remarks>
    public static class StatePhasePropertyHelper
    {
        /// <summary>Serialized name of the dictionary backing field inside <see cref="StatePhase"/>.</summary>
        public const string SequenceRelativeName = "_sequence";

        /// <summary>Pick order for auto-assigned keys (Standby first, None last).</summary>
        private static readonly EPhaseType[] KeyPriority = {
            EPhaseType.Standby, EPhaseType.Windup, EPhaseType.Active, EPhaseType.Recover, EPhaseType.None
        };

        /// <summary>
        /// Mutable row-count memory for the growth-gated autofill. One instance is shared between the builder's
        /// autofill callback and the timeline split, so a split-inserted row (which already carries a valid key)
        /// is never mistaken for a fresh "+" add.
        /// </summary>
        public sealed class AutofillRowCount
        {
            /// <summary>Array size seen at the last autofill pass; -1 = not initialized (the first pass never autofills).</summary>
            public int LastRowCount = -1;
        }

        /// <summary>
        /// Subscribes <c>TrackPropertyValue</c> on a sequence property AND on every row leaf
        /// (<c>key</c> / <c>value.Start</c> / <c>value.End</c> / <c>value.Cancellable</c>), deduplicated by
        /// <c>propertyPath</c> so re-watching after a rebuild never piles up subscriptions. Tracking the array
        /// alone is not enough: <c>TrackPropertyValue</c> on the array does not fire when only a child row changes.
        /// </summary>
        public sealed class SequenceLeafWatcher
        {
            private readonly VisualElement _owner;
            private readonly Action _onChanged;
            private readonly HashSet<string> _trackedPaths = new HashSet<string>();

            /// <param name="owner">Element the <c>TrackPropertyValue</c> subscriptions are registered on (lives and dies with the inspector piece).</param>
            /// <param name="onChanged">Callback invoked when the sequence size or any row leaf changes.</param>
            public SequenceLeafWatcher(VisualElement owner, Action onChanged)
            {
                _owner = owner;
                _onChanged = onChanged;
            }

            /// <summary>
            /// Tracks the sequence itself (size changes) plus all current row leaves. Safe to call again after
            /// every rebuild: paths already tracked are skipped, only new ones get a subscription.
            /// </summary>
            public void Watch(SerializedProperty sequence)
            {
                if (_owner == null || sequence == null || !sequence.isArray)
                    return;

                Track(sequence);

                int count = sequence.arraySize;
                for (int i = 0; i < count; i++)
                {
                    SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                    Track(RowKey(row));
                    Track(RowStart(row));
                    Track(RowEnd(row));
                    Track(RowCancellable(row));
                }
            }

            private void Track(SerializedProperty property)
            {
                if (property == null)
                    return;

                if (_trackedPaths.Add(property.propertyPath))
                    _owner.TrackPropertyValue(property, _ => _onChanged());
            }
        }

        /// <summary>
        /// Resolves a serialized property by trying each candidate name in order (current field name first).
        /// </summary>
        /// <param name="serializedObject">The serialized object to search in.</param>
        /// <param name="names">Candidate property names, current name first.</param>
        /// <returns>The first property found, or null when none of the names resolves.</returns>
        public static SerializedProperty ResolveProperty(SerializedObject serializedObject, params string[] names)
        {
            if (serializedObject == null || names == null)
                return null;

            foreach (string name in names)
            {
                SerializedProperty property = serializedObject.FindProperty(name);
                if (property != null)
                    return property;
            }

            return null;
        }

        /// <summary>Serialized name of the <see cref="StateSO.DatalessState">DatalessState</see> flag. Single source shared by the whole inspector chain.</summary>
        public static readonly string[] DatalessNames = { "DatalessState" };

        /// <summary>Serialized name of the phases field.</summary>
        public static readonly string[] PhasesNames = { "StatePhases" };

        /// <summary>Serialized name of the read-only cancellable flag.</summary>
        public static readonly string[] CanBeCancellableNames = { "CanBeCancellable" };

        /// <summary>Resolves the <see cref="StateSO.DatalessState">DatalessState</see> property.</summary>
        public static SerializedProperty ResolveDataless(SerializedObject serializedObject) => ResolveProperty(serializedObject, DatalessNames);

        /// <summary>Resolves the <see cref="StatePhase"/> property.</summary>
        public static SerializedProperty ResolvePhases(SerializedObject serializedObject) => ResolveProperty(serializedObject, PhasesNames);

        /// <summary>Resolves the read-only cancellable flag.</summary>
        public static SerializedProperty ResolveCanBeCancellable(SerializedObject serializedObject) => ResolveProperty(serializedObject, CanBeCancellableNames);

        /// <summary>Resolves the <c>_sequence</c> array property straight from the serialized object — never caches a stale handle across external <c>Update()</c> calls.</summary>
        public static SerializedProperty ResolveSequence(SerializedObject serializedObject) => SequenceProp(ResolvePhases(serializedObject));

        /// <summary>Returns the <c>_sequence</c> array property of a <see cref="StatePhase"/> property (the native Unity 6 dictionary backing field).</summary>
        public static SerializedProperty SequenceProp(SerializedProperty phasesProperty)
        {
            return phasesProperty?.FindPropertyRelative(SequenceRelativeName);
        }

        /// <summary>The <c>key</c> (EPhaseType) property of a dictionary row.</summary>
        public static SerializedProperty RowKey(SerializedProperty row) => row?.FindPropertyRelative("key");

        /// <summary>The <c>value</c> (FrameInterval) property of a dictionary row.</summary>
        public static SerializedProperty RowValue(SerializedProperty row) => row?.FindPropertyRelative("value");

        /// <summary>The <c>value.Start</c> property of a dictionary row.</summary>
        public static SerializedProperty RowStart(SerializedProperty row) => RowValue(row)?.FindPropertyRelative("Start");

        /// <summary>The <c>value.End</c> property of a dictionary row.</summary>
        public static SerializedProperty RowEnd(SerializedProperty row) => RowValue(row)?.FindPropertyRelative("End");

        /// <summary>The <c>value.Cancellable</c> property of a dictionary row.</summary>
        public static SerializedProperty RowCancellable(SerializedProperty row) => RowValue(row)?.FindPropertyRelative("Cancellable");

        /// <summary>Extracts the array index from a row's <c>propertyPath</c> ("...Array.data[N]") — a plain string read, no reflection walk.</summary>
        public static int ArrayIndexOf(SerializedProperty row)
        {
            string path = row?.propertyPath;
            if (string.IsNullOrEmpty(path))
                return -1;

            int open = path.LastIndexOf('[');
            int close = path.LastIndexOf(']');
            if (open >= 0 && close > open && int.TryParse(path.Substring(open + 1, close - open - 1), out int index))
                return index;

            return -1;
        }

        /// <summary>
        /// Returns the <c>_sequence</c> array element property for a <c>…_sequence.Array.data[i].value</c> property
        /// (a FrameInterval dictionary row), parsed from the property path — no reflection walk. Null when the
        /// property is not a dictionary row value.
        /// </summary>
        public static SerializedProperty RowFromValueProperty(SerializedProperty valueProperty)
        {
            string path = valueProperty?.propertyPath;
            if (string.IsNullOrEmpty(path))
                return null;

            string marker = SequenceRelativeName + ".Array.data[";
            int markerIndex = path.IndexOf(marker, StringComparison.Ordinal);
            if (markerIndex < 0)
                return null;

            int open = markerIndex + marker.Length - 1; // the '['
            int close = path.IndexOf(']', open);
            if (close < 0 || !int.TryParse(path.Substring(open + 1, close - open - 1), out int index))
                return null;

            SerializedProperty sequence = valueProperty.serializedObject.FindProperty(
                path.Substring(0, markerIndex + SequenceRelativeName.Length));
            return sequence != null && sequence.isArray && index >= 0 && index < sequence.arraySize
                ? sequence.GetArrayElementAtIndex(index)
                : null;
        }

        /// <summary>
        /// Lower bound for a row's <see cref="FrameInterval.Start"/>: 0 for the first entry in sorted order, the
        /// previous sorted entry's <c>End + 1</c> afterwards — the contiguity rule the timeline knob drag enforces.
        /// Rows the runtime dictionary ignores are skipped (same as <see cref="EntriesSortedByStart"/>).
        /// </summary>
        public static int StartLowerBound(SerializedProperty row)
        {
            if (row == null)
                return 0;

            SerializedProperty sequence = ResolveSequence(row.serializedObject);
            if (sequence == null)
                return 0;

            int index = ArrayIndexOf(row);
            int lower = 0;
            foreach (KeyValuePair<int, SerializedProperty> pair in EntriesSortedByStart(sequence))
            {
                if (ArrayIndexOf(pair.Value) == index)
                    break;
                lower = (RowEnd(pair.Value)?.intValue ?? -1) + 1;
            }
            return lower;
        }

        /// <summary>
        /// Manual scan of <c>key.intValue</c> returning the array indices of the rows the runtime dictionary
        /// ignores: rows whose key is <see cref="EPhaseType.None"/> (the "null key" case) and rows whose key
        /// duplicates an earlier row's key (the first occurrence is kept, later ones are flagged).
        /// </summary>
        public static List<int> FindDuplicateOrNullKeyRows(SerializedProperty sequence)
        {
            var bad = new List<int>();
            if (sequence == null || !sequence.isArray)
                return bad;

            var seen = new HashSet<int>();
            int count = sequence.arraySize;

            for (int i = 0; i < count; i++)
            {
                int key = RowKey(sequence.GetArrayElementAtIndex(i))?.intValue ?? 0;

                if (key == (int)EPhaseType.None || !seen.Add(key))
                    bad.Add(i);
            }

            return bad;
        }

        /// <summary>
        /// First <see cref="EPhaseType"/> (in the <c>KeyPriority</c> order, None last) whose value is not
        /// already used as a key, or -1 when every phase type is taken.
        /// </summary>
        public static int PickUnusedKey(HashSet<int> usedKeyValues)
        {
            foreach (EPhaseType candidate in KeyPriority)
            {
                if (usedKeyValues == null || !usedKeyValues.Contains((int)candidate))
                    return (int)candidate;
            }

            return -1;
        }

        /// <summary>
        /// Reads the dictionary rows and returns them sorted by <see cref="FrameInterval.Start"/> (then End),
        /// each paired with its row <see cref="SerializedProperty"/>. Rows the runtime dictionary ignores
        /// (<see cref="FindDuplicateOrNullKeyRows"/>) are skipped, so a None/duplicate row never becomes a timeline
        /// entry. Sorting here is what makes dictionary reordering swap timeline regions/knobs instead of
        /// breaking them.
        /// </summary>
        public static List<KeyValuePair<int, SerializedProperty>> EntriesSortedByStart(SerializedProperty sequence)
        {
            var entries = new List<KeyValuePair<int, SerializedProperty>>();
            if (sequence == null || !sequence.isArray)
                return entries;

            var ignored = new HashSet<int>(FindDuplicateOrNullKeyRows(sequence));

            int count = sequence.arraySize;
            for (int i = 0; i < count; i++)
            {
                if (ignored.Contains(i))
                    continue;

                SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                entries.Add(new KeyValuePair<int, SerializedProperty>(RowKey(row)?.intValue ?? 0, row));
            }

            entries.Sort((a, b) =>
            {
                int startA = RowStart(a.Value)?.intValue ?? 0;
                int startB = RowStart(b.Value)?.intValue ?? 0;
                int cmp = startA.CompareTo(startB);
                return cmp != 0 ? cmp : (RowEnd(a.Value)?.intValue ?? 0).CompareTo(RowEnd(b.Value)?.intValue ?? 0);
            });

            return entries;
        }

        /// <summary>
        /// Frame span covered by the sequence: highest <see cref="FrameInterval.End"/> minus lowest
        /// <see cref="FrameInterval.Start"/> over the rows the runtime dictionary keeps (ignored rows skipped),
        /// or 0 when the sequence is empty — the same formula as <see cref="StatePhase.FrameSpan"/>, computed
        /// from serialized rows.
        /// </summary>
        public static int FrameSpan(SerializedProperty sequence)
        {
            if (sequence == null || !sequence.isArray || sequence.arraySize == 0)
                return 0;

            var ignored = new HashSet<int>(FindDuplicateOrNullKeyRows(sequence));

            int lowestStart = int.MaxValue;
            int highestEnd = int.MinValue;

            int count = sequence.arraySize;
            for (int i = 0; i < count; i++)
            {
                if (ignored.Contains(i))
                    continue;

                SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                int start = RowStart(row)?.intValue ?? 0;
                int end = RowEnd(row)?.intValue ?? 0;
                if (start < lowestStart)
                    lowestStart = start;
                if (end > highestEnd)
                    highestEnd = end;
            }

            return lowestStart == int.MaxValue ? 0 : highestEnd - lowestStart;
        }

        /// <summary>
        /// True iff at least one row the runtime dictionary keeps (ignored rows skipped) has
        /// <see cref="FrameInterval.Cancellable"/> set — the scan behind the CanBeCancellable sync.
        /// </summary>
        public static bool AnyRowCancellable(SerializedProperty sequence)
        {
            if (sequence == null || !sequence.isArray)
                return false;

            var ignored = new HashSet<int>(FindDuplicateOrNullKeyRows(sequence));

            int count = sequence.arraySize;
            for (int i = 0; i < count; i++)
            {
                if (ignored.Contains(i))
                    continue;

                if (RowCancellable(sequence.GetArrayElementAtIndex(i))?.boolValue == true)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Growth-gated autofill: rewrites the duplicate/<see cref="EPhaseType.None"/>-key rows — typically a fresh
        /// native "+" dictionary row — with an unused key (<see cref="PickUnusedKey"/> priority), the next free
        /// range <c>[maxEnd + 1, maxEnd + 2]</c> (first entry <c>[0, 1]</c>) and <c>Cancellable = true</c>.<br/>
        /// The rewrite only runs when the array GREW since the last pass (<paramref name="rowCount"/>): a manually
        /// set None/duplicate key is a legal temporary state (the runtime dictionary ignores it) and must NOT be
        /// rewritten. All writes go through <see cref="SerializedProperty"/> rows with Undo +
        /// <see cref="SerializedObject.ApplyModifiedProperties"/>.
        /// </summary>
        /// <param name="serializedObject">Serialized object owning the sequence.</param>
        /// <param name="sequence">The <c>_sequence</c> array property.</param>
        /// <param name="rowCount">Shared row-count memory (also updated by the timeline split after a split).</param>
        /// <returns>True when at least one row was rewritten.</returns>
        public static bool AutoFillNewRowsOnGrowth(SerializedObject serializedObject, SerializedProperty sequence, AutofillRowCount rowCount)
        {
            if (serializedObject == null || sequence == null || !sequence.isArray)
            {
                if (rowCount != null)
                    rowCount.LastRowCount = -1;
                return false;
            }

            int count = sequence.arraySize;
            bool grew = rowCount != null && rowCount.LastRowCount >= 0 && count > rowCount.LastRowCount;
            if (rowCount != null)
                rowCount.LastRowCount = count;

            if (!grew)
                return false;

            return RewriteIgnoredRows(serializedObject, sequence);
        }

        /// <summary>
        /// Rewrites every row the runtime dictionary would ignore (duplicate/None key) with an unused key, the
        /// next free range and Cancellable = true. Shared by <see cref="AutoFillNewRowsOnGrowth"/>.
        /// </summary>
        private static bool RewriteIgnoredRows(SerializedObject serializedObject, SerializedProperty sequence)
        {
            List<int> badRows = FindDuplicateOrNullKeyRows(sequence);
            if (badRows.Count == 0)
                return false;

            // First pass over the valid rows: keys already in use and the highest End among them
            // (ignored rows don't count, same as the legacy pass).
            var usedKeys = new HashSet<int>();
            var badSet = new HashSet<int>(badRows);
            int maxEnd = -1;

            int count = sequence.arraySize;
            for (int i = 0; i < count; i++)
            {
                if (badSet.Contains(i))
                    continue;

                SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                usedKeys.Add(RowKey(row)?.intValue ?? 0);
                maxEnd = Mathf.Max(maxEnd, RowEnd(row)?.intValue ?? 0);
            }

            // Compute every fix BEFORE touching the serialized object, so the Undo snapshot is only
            // taken when there is an actual write (no empty undo steps).
            var fixes = new List<(int Index, int Key, int Start, int End)>();
            foreach (int i in badRows)
            {
                int newKey = PickUnusedKey(usedKeys);
                if (newKey < 0)
                    break;

                fixes.Add((i, newKey, maxEnd + 1, maxEnd + 2));
                usedKeys.Add(newKey);
                maxEnd += 2;
            }

            if (fixes.Count == 0)
                return false;

            Undo.RecordObject(serializedObject.targetObject, "Auto-Fill Phase Entry");

            foreach ((int index, int key, int start, int end) in fixes)
            {
                SerializedProperty row = sequence.GetArrayElementAtIndex(index);
                SerializedProperty keyProp = RowKey(row);
                SerializedProperty startProp = RowStart(row);
                SerializedProperty endProp = RowEnd(row);
                SerializedProperty cancellableProp = RowCancellable(row);
                if (keyProp == null || startProp == null || endProp == null || cancellableProp == null)
                    continue;

                keyProp.intValue = key;
                startProp.intValue = start;
                endProp.intValue = end;
                cancellableProp.boolValue = true; // fresh phases are cancellable by default (see FrameInterval)
            }

            serializedObject.ApplyModifiedProperties();
            return true;
        }
    }
}

#endif
