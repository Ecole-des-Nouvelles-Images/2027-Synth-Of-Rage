#if UNITY_EDITOR

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.PropertyDrawers
{
    /// <summary>
    /// Draws the native dictionary inspector, then a full-width timeline below it: one colored region per phase entry
    /// (sorted by <see cref="FrameInterval.Start"/>, so dictionary reordering just swaps regions) and one draggable knob
    /// per boundary, which updates the adjacent entries' End / Start. Double-clicking a region splits it in two;
    /// newly added entries are auto-filled with the next free range.
    /// </summary>
    [CustomPropertyDrawer(typeof(StatePhase))]
    public class StatePhasePropertyDrawer : PropertyDrawer
    {
        private const float SliderHeight = 26f;
        private const float KnobWidth = 10f;
        private const float SpaceBelowSlider = 8f;

        private static readonly int KnobControlHint = "StatePhaseTimelineKnob".GetHashCode();
        private static readonly EPhaseType[] KeyPriority = {
            EPhaseType.Standby, EPhaseType.Windup, EPhaseType.Active, EPhaseType.Recover, EPhaseType.None
        };

        private int _dragKnobIndex = -1;
        private int _lastRowCount = -1;
        private GUIStyle _regionLabel;
        private GUIStyle _greyLabel;
        private GUIStyle _rightLabel;

        private GUIStyle RegionLabel => _regionLabel ??= CreateRegionLabel(Color.white);
        private GUIStyle GreyLabel => _greyLabel ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.grey } };

        /// <summary>Everything the timeline drawing and interaction needs, bundled to keep method signatures short.</summary>
        private readonly struct SliderContext
        {
            public readonly Rect Slider;
            public readonly List<KeyValuePair<EPhaseType, FrameInterval>> Entries;
            public readonly StatePhase Phase;
            public readonly SerializedProperty Property;
            public readonly int Min;
            public readonly int Max;

            /// <param name="entries">Entries sorted by <see cref="FrameInterval.Start"/>; the first/last define the slider range.</param>
            /// <remarks>Computes <see cref="Min"/>/<see cref="Max"/> from the sorted entries (max inclusive, at least min + 1).</remarks>
            public SliderContext(Rect slider, List<KeyValuePair<EPhaseType, FrameInterval>> entries, StatePhase phase, SerializedProperty property)
            {
                Slider = slider;
                Entries = entries;
                Phase = phase;
                Property = property;
                Min = entries[0].Value.Start;
                Max = entries[entries.Count - 1].Value.End;
                if (Max <= Min)
                    Max = Min + 1;
            }

            /// <summary>Maps a frame value to a pixel x inside <see cref="Slider"/> (the range is [Min, Max] inclusive).</summary>
            public float ValueToX(float value) => Slider.x + (value - Min) / (Max + 1 - Min) * Slider.width;

            /// <summary>Inverse of <see cref="ValueToX"/>: maps a pixel x back to a (fractional) frame value.</summary>
            public float XToValue(float x) => Min + (x - Slider.x) / Slider.width * (Max + 1 - Min);

            /// <summary>Draw/hit rect of the knob at the left edge of entry <paramref name="knobIndex"/>, i.e. the boundary between entries knobIndex-1 and knobIndex.</summary>
            public Rect KnobRect(int knobIndex)
            {
                float x = ValueToX(Entries[knobIndex].Value.Start);
                return new Rect(x - KnobWidth * 0.5f, Slider.y - 2f, KnobWidth, Slider.height + 4f);
            }

            /// <returns>The index of the knob under the mouse, or -1 if none is hit.</returns>
            public int KnobAt(Vector2 mousePosition)
            {
                for (int i = 1; i < Entries.Count; i++)
                {
                    if (KnobRect(i).Contains(mousePosition))
                        return i;
                }
                return -1;
            }

            public Rect RegionRect(int index)
            {
                float x0 = ValueToX(Entries[index].Value.Start);
                float x1 = ValueToX(Entries[index].Value.End + 1f);
                return Rect.MinMaxRect(x0, Slider.y, Mathf.Max(x1, x0 + 1f), Slider.yMax);
            }
        }

        /// <summary>Height of the native dictionary plus the timeline block (duration mention + title label + slider + range labels + bottom margin).</summary>
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            SerializedProperty sequence = property.FindPropertyRelative("_sequence");
            float height = EditorGUI.GetPropertyHeight(sequence, true);
            height += EditorGUIUtility.singleLineHeight; // "Duration : N frames" mention
            height += EditorGUIUtility.singleLineHeight; // "Phase Timeline" label
            height += SliderHeight;
            height += EditorGUIUtility.singleLineHeight; // range labels
            height += SpaceBelowSlider;
            return height;
        }

        /// <summary>
        /// Draws the dictionary with its native inspector, then the timeline slider below it. Auto-fills freshly added
        /// entries first, so they already appear with their assigned range on the slider.
        /// </summary>
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            // No serializedObject.Update() here on purpose: calling it mid-pass discards unapplied
            // changes made earlier in the same inspector (e.g. a toggle drawn above this drawer).
            AutoFillNewEntries(property);

            SerializedProperty sequence = property.FindPropertyRelative("_sequence");
            float dictionaryHeight = EditorGUI.GetPropertyHeight(sequence, true);

            // Default layout: keeps the native dictionary inspector (add / remove / reorder entries).
            Rect dictionaryRect = new Rect(position.x, position.y, position.width, dictionaryHeight);
            EditorGUI.PropertyField(dictionaryRect, sequence, label, true);

            Rect sliderArea = new Rect(position.x, position.y + dictionaryHeight, position.width, position.height - dictionaryHeight - 10);
            DrawTimelineSlider(sliderArea, property);
        }

        /// <summary>
        /// The native dictionary "+" button appends a blank row (default key, (0, 0) value) or duplicates the selected
        /// row (duplicate key). Both land as serialized rows that the runtime dictionary ignores, so the fix must happen
        /// at the SerializedProperty level: rewrite such rows with an unused <see cref="EPhaseType"/> key and the next
        /// free range (first entry [0, 1], then [maxEnd + 1, maxEnd + 2], ...).
        /// </summary>
        private void AutoFillNewEntries(SerializedProperty property)
        {
            SerializedProperty sequence = property.FindPropertyRelative("_sequence");

            if (sequence == null || !sequence.isArray)
            {
                _lastRowCount = -1;
                return;
            }

            int rowCount = sequence.arraySize;
            bool grew = _lastRowCount >= 0 && rowCount > _lastRowCount;

            DictionaryIgnoredEntries ignored = sequence.GetDictionaryIgnoredEntries();
            HashSet<int> ignoredRows = new HashSet<int>(ignored.duplicateEntryIndices.Concat(ignored.nullKeyEntryIndices));

            // First pass: collect the keys already in use and the highest End among the valid (non-ignored) rows.
            HashSet<int> usedKeys = new HashSet<int>();
            int maxEnd = -1;

            for (int i = 0; i < rowCount; i++)
            {
                if (ignoredRows.Contains(i))
                    continue;

                SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                usedKeys.Add(row.FindPropertyRelative("key").intValue);
                maxEnd = Mathf.Max(maxEnd, row.FindPropertyRelative("value").FindPropertyRelative("End").intValue);
            }

            // Second pass: fix the rows that came from a "+" click (duplicate/null key, or a fresh blank row).
            bool changed = false;

            for (int i = 0; i < rowCount; i++)
            {
                SerializedProperty row = sequence.GetArrayElementAtIndex(i);
                SerializedProperty key = row.FindPropertyRelative("key");
                SerializedProperty start = row.FindPropertyRelative("value").FindPropertyRelative("Start");
                SerializedProperty end = row.FindPropertyRelative("value").FindPropertyRelative("End");

                bool isFreshBlank = grew && key.intValue == (int)EPhaseType.None && start.intValue == 0 && end.intValue == 0;

                if (!ignoredRows.Contains(i) && !isFreshBlank)
                    continue;

                int newKey = PickUnusedKey(usedKeys);
                if (newKey < 0)
                    break;

                key.intValue = newKey;
                usedKeys.Add(newKey);
                start.intValue = maxEnd + 1;
                end.intValue = maxEnd + 2;
                maxEnd += 2;
                changed = true;
            }

            if (changed)
                property.serializedObject.ApplyModifiedProperties();

            _lastRowCount = rowCount;
        }

        /// <summary>
        /// Builds the start-sorted entry list and the <see cref="SliderContext"/>, then draws the title, regions, knobs
        /// and range labels, and finally processes mouse input. Sorting here is what makes dictionary reordering
        /// swap regions/knobs instead of breaking them.
        /// </summary>
        private void DrawTimelineSlider(Rect area, SerializedProperty property)
        {
            StatePhase statePhase = GetTargetObject(property) as StatePhase;

            if (statePhase?.Phases == null || statePhase.Phases.Count == 0)
            {
                // Keep the same bottom margin as the timeline: the HelpBox stops SpaceBelowSlider above the area's bottom.
                Rect helpBoxArea = new Rect(area.x, area.y, area.width, area.height - SpaceBelowSlider);
                EditorGUI.HelpBox(helpBoxArea, "This state doesn't have a predefined duration.⏱️\nIf that's not the case, add an entry in the sequence dictionary above.", MessageType.Warning);
                return;
            }

            // Sort by interval start so a dictionary reorder swaps regions / knobs instead of breaking them.
            List<KeyValuePair<EPhaseType, FrameInterval>> entries = statePhase.Phases
                .OrderBy(pair => pair.Value.Start)
                .ThenBy(pair => pair.Value.End)
                .ToList();

            Rect durationRect = new Rect(area.x, area.y, area.width, EditorGUIUtility.singleLineHeight);
            Rect labelRect = new Rect(area.x, durationRect.yMax, area.width, EditorGUIUtility.singleLineHeight);
            Rect slider = new Rect(area.x, labelRect.yMax, area.width, SliderHeight);
            Rect labelRow = new Rect(area.x, slider.yMax, area.width, EditorGUIUtility.singleLineHeight);

            SliderContext ctx = new SliderContext(slider, entries, statePhase, property);

            GUI.Label(durationRect, $"Duration : {statePhase.FrameSpan} frames", GreyLabel);
            EditorGUI.LabelField(labelRect, "Phase Timeline", EditorStyles.miniBoldLabel);
            DrawRegionFills(ctx);
            DrawKnobs(ctx);
            DrawRegionLabels(ctx); // drawn after the knobs so a dragged knob never covers the text (flicker)
            DrawRangeLabels(labelRow, ctx);
            HandleKnobEvents(ctx);
        }

        /// <summary>
        /// Fills the slider background, then one colored rect per entry. The region spans [Start, End] inclusive, so
        /// adjacent regions touch exactly at their knob.
        /// </summary>
        private void DrawRegionFills(SliderContext ctx)
        {
            EditorGUI.DrawRect(ctx.Slider, new Color(0.16f, 0.16f, 0.16f, 1f));

            for (int i = 0; i < ctx.Entries.Count; i++)
            {
                Color color = ColorFor(ctx.Entries[i].Key);
                color.a = 0.85f;
                EditorGUI.DrawRect(ctx.RegionRect(i), color);
            }

            Color border = new Color(0f, 0f, 0f, 0.6f);
            EditorGUI.DrawRect(new Rect(ctx.Slider.x, ctx.Slider.y, ctx.Slider.width, 1f), border);
            EditorGUI.DrawRect(new Rect(ctx.Slider.x, ctx.Slider.yMax - 1f, ctx.Slider.width, 1f), border);
            EditorGUI.DrawRect(new Rect(ctx.Slider.x, ctx.Slider.y, 1f, ctx.Slider.height), border);
            EditorGUI.DrawRect(new Rect(ctx.Slider.xMax - 1f, ctx.Slider.y, 1f, ctx.Slider.height), border);
        }

        /// <summary>
        /// Draws the key name centered in each region with a single fixed white style, so the text color never
        /// changes while a knob is dragged. The label is only drawn when the region is wide enough.
        /// </summary>
        private void DrawRegionLabels(SliderContext ctx)
        {
            for (int i = 0; i < ctx.Entries.Count; i++)
            {
                Rect region = ctx.RegionRect(i);
                string text = ctx.Entries[i].Key.ToString();

                if (region.width > RegionLabel.CalcSize(new GUIContent(text)).x + 8f)
                    GUI.Label(region, text, RegionLabel);
            }
        }

        /// <summary>
        /// Draws one knob per interior boundary (n entries = n-1 knobs). The dragged knob is highlighted and every knob
        /// carries a tooltip with the adjacent End / Start values it controls.
        /// </summary>
        private void DrawKnobs(SliderContext ctx)
        {
            for (int i = 1; i < ctx.Entries.Count; i++)
            {
                Rect knob = ctx.KnobRect(i);
                bool dragging = _dragKnobIndex == i;

                EditorGUI.DrawRect(new Rect(knob.x - 1f, knob.y - 1f, knob.width + 2f, knob.height + 2f), new Color(0f, 0f, 0f, 0.7f));
                EditorGUI.DrawRect(knob, dragging ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f));

                string tooltip = $"{ctx.Entries[i - 1].Key}.End = {ctx.Entries[i].Value.Start - 1} / {ctx.Entries[i].Key}.Start = {ctx.Entries[i].Value.Start}";
                GUI.Label(knob, new GUIContent(string.Empty, tooltip));
            }
        }

        /// <summary>Draws the first and last frame values at the left/right ends below the slider.</summary>
        private void DrawRangeLabels(Rect labelRow, SliderContext ctx)
        {
            GUI.Label(new Rect(labelRow.x, labelRow.y, 80f, labelRow.height), ctx.Min.ToString(), EditorStyles.miniLabel);

            _rightLabel ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(labelRow.xMax - 80f, labelRow.y, 80f, labelRow.height), ctx.Max.ToString(), _rightLabel);
        }

        /// <summary>
        /// Routes the slider's mouse events: MouseDown starts a knob drag (hotControl) or a double-click split,
        /// MouseDrag moves the active knob, MouseUp releases it.
        /// </summary>
        private void HandleKnobEvents(SliderContext ctx)
        {
            Event current = Event.current;
            int controlId = GUIUtility.GetControlID(KnobControlHint, FocusType.Passive, ctx.Slider);

            switch (current.GetTypeForControl(controlId))
            {
                case EventType.MouseDown:
                    HandleMouseDown(ctx, controlId);
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlId && _dragKnobIndex >= 0)
                    {
                        ApplyKnobDrag(ctx, _dragKnobIndex, current.mousePosition);
                        current.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlId)
                    {
                        GUIUtility.hotControl = 0;
                        _dragKnobIndex = -1;
                        current.Use();
                    }
                    break;
            }
        }

        /// <summary>
        /// MouseDown: if a knob is hit, capture hotControl and start dragging it; otherwise, only on a double-click
        /// (<see cref="Event.clickCount"/> >= 2) inside the slider, split the region under the mouse. Single clicks are
        /// left alone so they don't interfere with other inspector controls.
        /// </summary>
        private void HandleMouseDown(SliderContext ctx, int controlId)
        {
            Event current = Event.current;
            int hit = ctx.KnobAt(current.mousePosition);

            if (hit >= 0)
            {
                GUIUtility.hotControl = controlId;
                _dragKnobIndex = hit;
                ApplyKnobDrag(ctx, hit, current.mousePosition);
                current.Use();
            }
            else if (ctx.Slider.Contains(current.mousePosition) && current.clickCount >= 2)
            {
                TrySplitRegionAt(ctx, current.mousePosition);
                current.Use();
            }
        }

        /// <summary>
        /// Writes the dragged boundary into the two adjacent entries: previous End = boundary, next Start = boundary + 1,
        /// so the regions stay contiguous. The change goes through Undo + SetDirty + serializedObject.Update() so the
        /// dictionary inspector reflects it immediately.
        /// </summary>
        private void ApplyKnobDrag(SliderContext ctx, int knobIndex, Vector2 mousePosition)
        {
            if (ctx.Phase?.Phases == null)
                return;

            int boundary = ComputeClampedBoundary(ctx, knobIndex, mousePosition);
            if (boundary < 0)
                return;

            if (ctx.Entries[knobIndex - 1].Value.End == boundary && ctx.Entries[knobIndex].Value.Start == boundary + 1)
                return;

            Undo.RecordObject(ctx.Property.serializedObject.targetObject, "Move Phase Boundary");
            ctx.Phase.Phases[ctx.Entries[knobIndex - 1].Key] = new FrameInterval(ctx.Entries[knobIndex - 1].Value.Start, boundary);
            ctx.Phase.Phases[ctx.Entries[knobIndex].Key] = new FrameInterval(boundary + 1, ctx.Entries[knobIndex].Value.End);
            EditorUtility.SetDirty(ctx.Property.serializedObject.targetObject);
            ctx.Property.serializedObject.Update();
            GUI.changed = true;
        }

        /// <summary>Returns the dragged boundary value, clamped between its neighboring knobs, or -1 if it cannot move.</summary>
        private static int ComputeClampedBoundary(SliderContext ctx, int knobIndex, Vector2 mousePosition)
        {
            int boundary = Mathf.RoundToInt(ctx.XToValue(mousePosition.x)) - 1;
            int lo = ctx.Entries[knobIndex - 1].Value.Start;
            int hi = ctx.Entries[knobIndex].Value.End - 1;

            if (knobIndex < ctx.Entries.Count - 1)
                hi = Mathf.Min(hi, ctx.Entries[knobIndex + 1].Value.Start - 2);

            return lo > hi ? -1 : Mathf.Clamp(boundary, lo, hi);
        }

        /// <summary>
        /// Splits the region under the mouse at the clicked frame: [S, f-1] stays, a new entry gets [f, E]. Regions
        /// with fewer than 3 frames are not split (not enough frames to divide), so no degenerate sliver is created.
        /// </summary>
        private void TrySplitRegionAt(SliderContext ctx, Vector2 mousePosition)
        {
            if (ctx.Phase?.Phases == null)
                return;

            int frame = Mathf.RoundToInt(ctx.XToValue(mousePosition.x));

            foreach (KeyValuePair<EPhaseType, FrameInterval> pair in ctx.Entries)
            {
                if (frame < pair.Value.Start || frame > pair.Value.End || pair.Value.End - pair.Value.Start < 2)
                    continue;

                int newKey = PickUnusedKey(ctx.Phase.Phases.Keys.Select(k => (int)k).ToHashSet());
                if (newKey < 0)
                    return;

                int split = Mathf.Clamp(frame, pair.Value.Start + 1, pair.Value.End);

                Undo.RecordObject(ctx.Property.serializedObject.targetObject, "Split Phase Region");
                ctx.Phase.Phases[pair.Key] = new FrameInterval(pair.Value.Start, split - 1);
                ctx.Phase.Phases[(EPhaseType)newKey] = new FrameInterval(split, pair.Value.End);
                EditorUtility.SetDirty(ctx.Property.serializedObject.targetObject);
                ctx.Property.serializedObject.Update();

                // The split added a row on purpose; don't let AutoFillNewEntries treat it as a fresh dictionary add.
                _lastRowCount = ctx.Phase.Phases.Count;
                GUI.changed = true;
                return;
            }
        }

        /// <summary>
        /// First <see cref="EPhaseType"/> (in <see cref="KeyPriority"/> order, None last) whose value is not already used
        /// as a key, or -1 when every phase type is taken (the dictionary then cannot hold another entry).
        /// </summary>
        private static int PickUnusedKey(HashSet<int> usedKeyValues)
        {
            foreach (EPhaseType candidate in KeyPriority)
            {
                if (!usedKeyValues.Contains((int)candidate))
                    return (int)candidate;
            }
            return -1;
        }

        private static GUIStyle CreateRegionLabel(Color textColor)
        {
            GUIStyle style = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = textColor;
            return style;
        }

        /// <summary>
        /// Fixed color per phase type, so a key keeps its region color across dictionary reorderings and repaints;
        /// hash-based fallback for any future enum value.
        /// </summary>
        private static Color ColorFor(EPhaseType type)
        {
            return type switch
            {
                EPhaseType.None => new Color(0.55f, 0.55f, 0.55f),
                EPhaseType.Standby => new Color(0.35f, 0.65f, 1f),
                EPhaseType.Windup => new Color(1f, 0.8f, 0.2f),
                EPhaseType.Active => new Color(0.95f, 0.3f, 0.3f),
                EPhaseType.Recover => new Color(0.4f, 0.85f, 0.45f),
                _ => Color.HSVToRGB((type.GetHashCode() & 0x7fffffff) % 360 / 360f, 0.6f, 0.9f)
            };
        }

        /// <summary>Resolves the managed object behind a <see cref="SerializedProperty"/> by walking its property path.</summary>
        private static object GetTargetObject(SerializedProperty property)
        {
            object target = property.serializedObject.targetObject;
            string[] elements = property.propertyPath.Replace(".Array.data[", "[").Split('.');

            foreach (string element in elements)
            {
                if (target == null)
                    return null;

                if (element.Contains("["))
                {
                    string fieldName = element.Substring(0, element.IndexOf('['));
                    int index = int.Parse(element.Substring(element.IndexOf('[') + 1, element.IndexOf(']') - element.IndexOf('[') - 1));
                    target = GetFieldValue(target, fieldName) is IList list ? list[index] : null;
                }
                else
                {
                    target = GetFieldValue(target, element);
                }
            }

            return target;
        }

        private static object GetFieldValue(object obj, string fieldName)
        {
            Type type = obj.GetType();

            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                    return field.GetValue(obj);
                type = type.BaseType;
            }

            return null;
        }
    }
}

#endif
