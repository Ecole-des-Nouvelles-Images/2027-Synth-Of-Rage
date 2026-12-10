#if UNITY_EDITOR

using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.UTK
{
    /// <summary>
    /// Phase timeline for <c>StateSO</c> assets: one colored region per <c>StatePhases._sequence</c> entry
    /// (sorted by <see cref="FrameInterval.Start"/>), painted in the <c>generateVisualContent</c> callback with
    /// <see cref="Painter2D"/> — background, region fills, dark hatch on non-cancellable regions, border,
    /// draggable boundary knobs. Child labels show region names, the min/max range and "Duration : N frames";
    /// child buttons under the slider hold one ✂️/⛔ toggle per phase. One <see cref="PointerManipulator"/> handles
    /// knob hit-test + drag (writes the adjacent rows' End/Start) and double-click region split.<br/>
    /// Every read and write goes through <see cref="SerializedProperty"/> rows (see
    /// <see cref="StatePhasePropertyHelper"/>): the managed dictionary is never mutated — refreshes use
    /// <c>TrackPropertyValue</c> + <see cref="VisualElement.MarkDirtyRepaint"/>, writes are wrapped in
    /// <see cref="Undo.RecordObject(UnityEngine.Object,string)"/> + <see cref="SerializedObject.ApplyModifiedProperties"/>.
    /// </summary>
    /// <remarks>
    /// ⚠️ Editor-only: the whole file is guarded by <c>#if UNITY_EDITOR</c>.<br/>
    /// ⚠️ Multi-selection: timeline edits apply to a single target only (<see cref="Editable"/>); the timeline
    /// still displays the first target's data when several are selected.<br/>
    /// ⚠️ <see cref="Painter2D"/> has no clip API, so hatch segments are clipped to their region rect manually
    /// in code.
    /// </remarks>
    public class StatePhaseTimelineElement : VisualElement
    {
        /// <summary>USS class of the root of this element.</summary>
        public const string UssClassName = "timeline";
        /// <summary>USS class of the "Duration : N frames" label.</summary>
        public const string UssDurationClass = "timeline-duration";
        /// <summary>USS class of the "Phase Timeline" title label.</summary>
        public const string UssTitleClass = "timeline-title";
        /// <summary>USS class of the painted slider strip.</summary>
        public const string UssSliderClass = "timeline-slider";
        /// <summary>USS class of the region name labels over the slider.</summary>
        public const string UssRegionLabelClass = "timeline-region-label";
        /// <summary>USS class of the min/max range row.</summary>
        public const string UssRangeRowClass = "timeline-range-row";
        /// <summary>USS class of the emoji buttons row.</summary>
        public const string UssButtonsRowClass = "timeline-buttons-row";
        /// <summary>USS class of one ✂️/⛔ button.</summary>
        public const string UssMarkButtonClass = "timeline-mark-button";
        /// <summary>USS class of the empty-dictionary warning.</summary>
        public const string UssEmptyClass = "timeline-empty";

        // Slider strip metrics.
        private const float SliderHeight = 26f;
        private const float KnobWidth = 10f;
        private const float HatchSpacing = 6f;
        private const float MinButtonWidth = 16f;
        private const string CancellableMark = "✂️";
        private const string BlockedMark = "⛔";
        private const string EmptyText = "This state doesn't have a predefined duration.⏱️\nIf that's not the case, add an entry in the sequence dictionary above.";

        /// <summary>One sorted timeline entry: the dictionary key plus the data read from its serialized row.</summary>
        private struct Entry
        {
            public int Key;
            public int ArrayIndex;
            public int Start;
            public int End;
            public bool Cancellable;
        }

        private SerializedObject _serializedObject;
        private StatePhasePropertyHelper.SequenceLeafWatcher _watcher;
        private StatePhasePropertyHelper.AutofillRowCount _rowCount;

        private readonly Label _durationLabel;
        private readonly Label _titleLabel;
        private readonly SliderStrip _slider;
        private readonly VisualElement _rangeRow;
        private readonly Label _rangeMinLabel;
        private readonly Label _rangeMaxLabel;
        private readonly VisualElement _buttonsRow;
        private readonly HelpBox _emptyHelp;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<Label> _regionLabels = new List<Label>();
        private readonly List<float> _regionLabelTextWidths = new List<float>();
        private readonly List<Button> _markButtons = new List<Button>();

        private int _min;
        private int _max;
        private int _dragKnobIndex = -1;

        public StatePhaseTimelineElement()
        {
            AddToClassList(UssClassName);

            _durationLabel = new Label { name = "duration-label" };
            _durationLabel.AddToClassList(UssDurationClass);

            _titleLabel = new Label("Phase Timeline") { name = "title-label" };
            _titleLabel.AddToClassList(UssTitleClass);

            _slider = new SliderStrip(this) { name = "slider" };
            _slider.AddToClassList(UssSliderClass);
            _slider.AddManipulator(new KnobManipulator(this));
            _slider.RegisterCallback<GeometryChangedEvent>(_ => RelayoutChildren());

            _rangeMinLabel = new Label { name = "range-min" };
            _rangeMaxLabel = new Label { name = "range-max" };
            _rangeRow = new VisualElement { name = "range-row" };
            _rangeRow.AddToClassList(UssRangeRowClass);
            _rangeRow.Add(_rangeMinLabel);
            _rangeRow.Add(_rangeMaxLabel);

            _buttonsRow = new VisualElement { name = "buttons-row" };
            _buttonsRow.AddToClassList(UssButtonsRowClass);

            // ⚠️ On 6000.7.0b2 HelpBox lives in UnityEngine.UIElements and takes HelpBoxMessageType
            // (UnityEditor.UIElements.HelpBox/MessageType were removed in this beta).
            _emptyHelp = new HelpBox(EmptyText, HelpBoxMessageType.Warning) { name = "timeline-empty" };
            _emptyHelp.AddToClassList(UssEmptyClass);

            Add(_durationLabel);
            Add(_titleLabel);
            Add(_slider);
            Add(_rangeRow);
            Add(_buttonsRow);
            Add(_emptyHelp);
        }

        /// <summary>Timeline edits write through the serialized object, so they are only enabled for a single selected target.</summary>
        private bool Editable => _serializedObject != null && _serializedObject.targetObjects.Length == 1;

        /// <summary>
        /// Binds this element to the <c>StatePhases._sequence</c> property of <paramref name="serializedObject"/>:
        /// rebuilds on every change of the sequence or of any row leaf via
        /// <see cref="StatePhasePropertyHelper.SequenceLeafWatcher"/> (tracking the array alone does not fire on
        /// child edits).
        /// </summary>
        /// <param name="serializedObject">Serialized object of the inspected target.</param>
        /// <param name="sequenceProperty">The <c>StatePhases._sequence</c> array property.</param>
        /// <param name="rowCount">Shared autofill row-count memory (also updated by the timeline after a split, so a split row is not mistaken for a fresh add). May be null.</param>
        public void BindTimeline(SerializedObject serializedObject, SerializedProperty sequenceProperty, StatePhasePropertyHelper.AutofillRowCount rowCount = null)
        {
            _serializedObject = serializedObject;
            _rowCount = rowCount;

            _watcher = new StatePhasePropertyHelper.SequenceLeafWatcher(this, Rebuild);
            if (sequenceProperty != null)
                _watcher.Watch(sequenceProperty);

            Rebuild();
        }

        /// <summary>Re-finds the sequence property from the serialized object (never caches a stale handle across external <c>Update()</c> calls).</summary>
        private SerializedProperty CurrentSequence()
        {
            return _serializedObject == null ? null : StatePhasePropertyHelper.ResolveSequence(_serializedObject);
        }

        private float SliderWidth
        {
            get
            {
                float width = _slider.contentRect.width;
                return width > 0f ? width : _slider.layout.width;
            }
        }

        /// <summary>Maps a frame value to a pixel x inside the slider (the range is [Min, Max] inclusive).</summary>
        private float ValueToX(float value, float width) => (value - _min) / (_max + 1 - _min) * width;

        /// <summary>Inverse of <see cref="ValueToX"/>.</summary>
        private float XToValue(float x, float width) => _min + x / width * (_max + 1 - _min);

        /// <summary>Region rect of entry <paramref name="index"/> in slider-local pixels: spans [Start, End] inclusive, so adjacent regions touch at their knob.</summary>
        private Rect RegionRect(int index, float width)
        {
            float x0 = ValueToX(_entries[index].Start, width);
            float x1 = ValueToX(_entries[index].End + 1f, width);
            return Rect.MinMaxRect(x0, 0f, Mathf.Max(x1, x0 + 1f), SliderHeight);
        }

        /// <summary>Draw/hit rect of the knob at the left edge of entry <paramref name="knobIndex"/> (boundary between knobIndex-1 and knobIndex).</summary>
        private Rect KnobRect(int knobIndex, float width)
        {
            float x = ValueToX(_entries[knobIndex].Start, width);
            return new Rect(x - KnobWidth * 0.5f, -2f, KnobWidth, SliderHeight + 4f);
        }

        /// <summary>Returns the index of the knob under the given slider-local position, or -1.</summary>
        private int KnobAt(Vector2 localPosition)
        {
            float width = SliderWidth;
            if (width <= 0f)
                return -1;

            for (int i = 1; i < _entries.Count; i++)
            {
                if (KnobRect(i, width).Contains(localPosition))
                    return i;
            }

            return -1;
        }

        private bool SliderContains(Vector2 localPosition)
        {
            float width = SliderWidth;
            return width > 0f && new Rect(0f, 0f, width, SliderHeight).Contains(localPosition);
        }

        private string KnobTooltip(int knobIndex)
        {
            return $"{((EPhaseType)_entries[knobIndex - 1].Key)}.End = {_entries[knobIndex].Start - 1} / {((EPhaseType)_entries[knobIndex].Key)}.Start = {_entries[knobIndex].Start}";
        }

        /// <summary>
        /// Re-reads the sequence rows and rebuilds all children (labels, buttons) + repaint. Called on
        /// <c>TrackPropertyValue(sequence)</c> and after every local write.
        /// </summary>
        private void Rebuild()
        {
            SerializedProperty sequence = CurrentSequence();
            _entries.Clear();
            _watcher?.Watch(sequence); // track newly added row leaves (dedup by path)

            if (sequence != null && sequence.isArray)
            {
                foreach (KeyValuePair<int, SerializedProperty> pair in StatePhasePropertyHelper.EntriesSortedByStart(sequence))
                {
                    SerializedProperty row = pair.Value;
                    _entries.Add(new Entry
                    {
                        Key = pair.Key,
                        ArrayIndex = StatePhasePropertyHelper.ArrayIndexOf(row),
                        Start = StatePhasePropertyHelper.RowStart(row)?.intValue ?? 0,
                        End = StatePhasePropertyHelper.RowEnd(row)?.intValue ?? 0,
                        Cancellable = StatePhasePropertyHelper.RowCancellable(row)?.boolValue ?? false
                    });
                }
            }

            if (_entries.Count == 0)
            {
                // Empty dictionary: only the warning HelpBox.
                SetTimelineVisible(false);
                _emptyHelp.style.display = DisplayStyle.Flex;
                _slider.MarkDirtyRepaint();
                return;
            }

            SetTimelineVisible(true);
            _emptyHelp.style.display = DisplayStyle.None;

            _min = _entries[0].Start;
            _max = _entries[_entries.Count - 1].End;
            if (_max <= _min)
                _max = _min + 1;

            _durationLabel.text = $"Duration : {StatePhasePropertyHelper.FrameSpan(sequence)} frames";
            _rangeMinLabel.text = _min.ToString();
            _rangeMaxLabel.text = _max.ToString();

            RebuildRegionLabels();
            RebuildMarkButtons();
            RelayoutChildren();
            _slider.MarkDirtyRepaint();
        }

        private void SetTimelineVisible(bool visible)
        {
            DisplayStyle display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _durationLabel.style.display = display;
            _titleLabel.style.display = display;
            _slider.style.display = display;
            _rangeRow.style.display = display;
            _buttonsRow.style.display = display;
        }

        /// <summary>
        /// Rebuilds the region name labels (one per entry, shown only when the region is wide enough for the text).
        /// <c>MeasureTextSize</c> is only called once a label is on a panel — before that it reads
        /// <c>panel.dpi</c> and logs a "not on a panel" warning on every rebuild. Until then the text width is an
        /// estimate; the label self-clips through USS (<c>overflow: hidden; white-space: nowrap;
        /// <c>text-overflow: ellipsis</c> on <c>.timeline-region-label</c>) and always gets
        /// <c>width = region width</c> in <see cref="RelayoutChildren"/>, so it can never overlay knobs or other
        /// regions.
        /// </summary>
        private void RebuildRegionLabels()
        {
            _slider.Clear();
            _regionLabels.Clear();
            _regionLabelTextWidths.Clear();

            for (int i = 0; i < _entries.Count; i++)
            {
                string text = ((EPhaseType)_entries[i].Key).ToString();
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.AddToClassList(UssRegionLabelClass);

                // "Only draw when the region is wide enough" check, evaluated in RelayoutChildren against the
                // current slider width. Estimate first (no panel yet), then refine with a real measurement once
                // the label is attached (panel != null → no DPI warning).
                float textWidth = EstimateTextWidth(text);

                _slider.Add(label);
                _regionLabels.Add(label);
                _regionLabelTextWidths.Add(textWidth);

                // One-shot refinement: measure only once the label is on a panel (MeasureTextSize needs panel.dpi).
                label.RegisterCallback<GeometryChangedEvent>(OnLabelGeometryChanged);
            }
        }

        /// <summary>One-shot <see cref="GeometryChangedEvent"/> handler: measures the label text once it is on a panel, then unregisters itself.</summary>
        private void OnLabelGeometryChanged(GeometryChangedEvent evt)
        {
            var label = evt.target as Label;
            if (label == null || label.panel == null)
                return;

            label.UnregisterCallback<GeometryChangedEvent>(OnLabelGeometryChanged);
            MeasureLabelWhenOnPanel(label, label.text);
        }

        /// <summary>
        /// Refines the estimated text width of <paramref name="label"/> with a real <c>MeasureTextSize</c> — only
        /// safe when the label is on a panel — and re-evaluates the label visibility.
        /// </summary>
        private void MeasureLabelWhenOnPanel(Label label, string text)
        {
            if (label.panel == null)
                return;

            float width = label.MeasureTextSize(text, 0f, MeasureMode.AtMost, float.MaxValue, MeasureMode.AtMost).x;
            int index = _regionLabels.IndexOf(label);
            if (index >= 0 && index < _regionLabelTextWidths.Count)
            {
                _regionLabelTextWidths[index] = width;
                RelayoutChildren();
            }
        }

        /// <summary>Estimated text width in pixels (used until the label is on a panel and can be measured): ~0.55 em per character at the default 12 px editor font.</summary>
        private static float EstimateTextWidth(string text)
        {
            const float fontSize = 12f;
            return (text?.Length ?? 0) * fontSize * 0.55f;
        }

        /// <summary>Rebuilds the ✂️/⛔ buttons row (one per entry, positioned by <see cref="ValueToX"/>, width = span, min 16px).</summary>
        private void RebuildMarkButtons()
        {
            _buttonsRow.Clear();
            _markButtons.Clear();

            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                int arrayIndex = entry.ArrayIndex;
                string mark = entry.Cancellable ? CancellableMark : BlockedMark;
                string state = entry.Cancellable ? "cancellable" : "not cancellable";

                var button = new Button(() => ToggleCancellable(arrayIndex))
                {
                    name = $"mark-{i}",
                    text = mark,
                    tooltip = $"{((EPhaseType)entry.Key)} [{entry.Start}-{entry.End}]: {state} — click to toggle"
                };
                button.AddToClassList(UssMarkButtonClass);
                button.SetEnabled(Editable);

                _buttonsRow.Add(button);
                _markButtons.Add(button);
            }
        }

        /// <summary>Repositions the region labels and buttons from the current slider width (called on geometry change and rebuild).</summary>
        private void RelayoutChildren()
        {
            float width = SliderWidth;
            if (width <= 0f || _entries.Count == 0)
                return;

            for (int i = 0; i < _entries.Count; i++)
            {
                Rect region = RegionRect(i, width);

                if (i < _regionLabels.Count)
                {
                    Label label = _regionLabels[i];
                    label.style.left = region.x;
                    label.style.width = region.width;
                    // Re-evaluate the "wide enough" check against the current width.
                    label.style.display = region.width > _regionLabelTextWidths[i] + 8f ? DisplayStyle.Flex : DisplayStyle.None;
                }

                if (i < _markButtons.Count)
                {
                    float x0 = ValueToX(_entries[i].Start, width);
                    float x1 = ValueToX(_entries[i].End + 1f, width);
                    Button button = _markButtons[i];
                    button.style.left = x0;
                    button.style.width = Mathf.Max(x1 - x0, MinButtonWidth);
                }
            }

            _slider.MarkDirtyRepaint();
        }

        /// <summary>
        /// Writes the dragged boundary into the two adjacent rows: previous End = boundary, next Start = boundary + 1
        /// (regions stay contiguous), clamped between the neighboring knobs, through <see cref="SerializedProperty"/>
        /// rows + Undo + apply.
        /// </summary>
        private void ApplyKnobDrag(int knobIndex, Vector2 localPosition)
        {
            if (!Editable || knobIndex < 1 || knobIndex >= _entries.Count)
                return;

            float width = SliderWidth;
            if (width <= 0f)
                return;

            int boundary = ComputeClampedBoundary(knobIndex, localPosition.x, width);
            if (boundary < 0)
                return;

            Entry prev = _entries[knobIndex - 1];
            Entry next = _entries[knobIndex];

            if (prev.End == boundary && next.Start == boundary + 1)
                return;

            SerializedProperty sequence = CurrentSequence();
            if (sequence == null || prev.ArrayIndex < 0 || next.ArrayIndex < 0)
                return;

            SerializedProperty prevRow = sequence.GetArrayElementAtIndex(prev.ArrayIndex);
            SerializedProperty nextRow = sequence.GetArrayElementAtIndex(next.ArrayIndex);

            Undo.RecordObject(_serializedObject.targetObject, "Move Phase Boundary");
            StatePhasePropertyHelper.RowEnd(prevRow).intValue = boundary;
            StatePhasePropertyHelper.RowStart(nextRow).intValue = boundary + 1;
            _serializedObject.ApplyModifiedProperties();

            Rebuild();
        }

        /// <summary>
        /// Returns the dragged boundary value, clamped between its neighboring knobs, or -1 if it cannot move —
        /// with a minimum span of 1 frame enforced on BOTH sides of the
        /// boundary: a region may never collapse to (Start == End) — e.g. (0,0) — because its FrameSpan would be 0
        /// and the runtime soft-lock warning would treat the state as open-ended.
        /// </summary>
        private int ComputeClampedBoundary(int knobIndex, float x, float width)
        {
            int boundary = Mathf.RoundToInt(XToValue(x, width)) - 1;
            int lo = _entries[knobIndex - 1].Start + 1; // prev.End = boundary must stay >= prev.Start + 1
            int hi = _entries[knobIndex].End - 2;         // next.Start = boundary + 1 must stay <= next.End - 1

            if (knobIndex < _entries.Count - 1)
                hi = Mathf.Min(hi, _entries[knobIndex + 1].Start - 2);

            return lo > hi ? -1 : Mathf.Clamp(boundary, lo, hi);
        }

        /// <summary>
        /// Double-click split: the region under the click becomes [S, split-1] and a
        /// new row (unused key, [split, E]) is inserted right after it. Regions with fewer than 3 frames
        /// (End - Start &lt; 2) are not split. All writes via <see cref="SerializedProperty"/> + Undo + apply.
        /// </summary>
        private void TrySplitRegionAt(Vector2 localPosition)
        {
            if (!Editable || _entries.Count == 0)
                return;

            float width = SliderWidth;
            if (width <= 0f)
                return;

            int frame = Mathf.RoundToInt(XToValue(localPosition.x, width));

            foreach (Entry entry in _entries)
            {
                if (frame < entry.Start || frame > entry.End || entry.End - entry.Start < 2)
                    continue;

                var usedKeys = new HashSet<int>();
                foreach (Entry other in _entries)
                    usedKeys.Add(other.Key);

                int newKey = StatePhasePropertyHelper.PickUnusedKey(usedKeys);
                if (newKey < 0)
                    return;

                int split = Mathf.Clamp(frame, entry.Start + 1, entry.End);

                SerializedProperty sequence = CurrentSequence();
                if (sequence == null || entry.ArrayIndex < 0)
                    return;

                Undo.RecordObject(_serializedObject.targetObject, "Split Phase Region");

                // Insert FIRST, then re-fetch BOTH row handles — handles fetched before
                // InsertArrayElementAtIndex are stale after the insert.
                sequence.InsertArrayElementAtIndex(entry.ArrayIndex + 1);
                SerializedProperty sourceRow = sequence.GetArrayElementAtIndex(entry.ArrayIndex);
                SerializedProperty newRow = sequence.GetArrayElementAtIndex(entry.ArrayIndex + 1);

                // Both halves get Cancellable = false.
                StatePhasePropertyHelper.RowEnd(sourceRow).intValue = split - 1;
                StatePhasePropertyHelper.RowCancellable(sourceRow).boolValue = false;
                StatePhasePropertyHelper.RowKey(newRow).intValue = newKey;
                StatePhasePropertyHelper.RowStart(newRow).intValue = split;
                StatePhasePropertyHelper.RowEnd(newRow).intValue = entry.End;
                StatePhasePropertyHelper.RowCancellable(newRow).boolValue = false;
                _serializedObject.ApplyModifiedProperties();

                // The split added a row on purpose; don't let the growth-gated autofill treat it as a fresh
                // dictionary add.
                if (_rowCount != null)
                    _rowCount.LastRowCount = sequence.arraySize;

                Rebuild();
                return;
            }
        }

        /// <summary>Flips the <see cref="FrameInterval.Cancellable"/> flag of one row through its serialized property (✂️/⛔ buttons).</summary>
        private void ToggleCancellable(int arrayIndex)
        {
            if (!Editable)
                return;

            SerializedProperty sequence = CurrentSequence();
            if (sequence == null || arrayIndex < 0 || arrayIndex >= sequence.arraySize)
                return;

            SerializedProperty row = sequence.GetArrayElementAtIndex(arrayIndex);
            SerializedProperty cancellable = StatePhasePropertyHelper.RowCancellable(row);
            if (cancellable == null)
                return;

            Undo.RecordObject(_serializedObject.targetObject, "Toggle Phase Cancellable");
            cancellable.boolValue = !cancellable.boolValue;
            _serializedObject.ApplyModifiedProperties();

            Rebuild();
        }

        /// <summary>Paints the slider strip: background, region fills, hatch on non-cancellable regions, border, knobs.</summary>
        private void Paint(MeshGenerationContext mgc)
        {
            Painter2D painter = mgc.painter2D;
            Rect rect = mgc.visualElement.contentRect;
            float width = rect.width;
            float height = rect.height;

            if (width <= 0f || height <= 0f || _entries.Count == 0)
                return;

            // Slider background.
            FillRect(painter, rect, new Color(0.16f, 0.16f, 0.16f, 1f));

            // One colored region per entry; non-cancellable regions get the dark hatch.
            for (int i = 0; i < _entries.Count; i++)
            {
                Color color = ColorFor((EPhaseType)_entries[i].Key);
                color.a = 0.85f;
                Rect region = RegionRect(i, width);
                region = new Rect(rect.x + region.x, rect.y + region.y, region.width, region.height);
                FillRect(painter, region, color);

                if (!_entries[i].Cancellable)
                    PaintHatch(painter, region);
            }

            // 1px border on each edge.
            Color border = new Color(0f, 0f, 0f, 0.6f);
            FillRect(painter, new Rect(rect.x, rect.y, width, 1f), border);
            FillRect(painter, new Rect(rect.x, rect.yMax - 1f, width, 1f), border);
            FillRect(painter, new Rect(rect.x, rect.y, 1f, height), border);
            FillRect(painter, new Rect(rect.xMax - 1f, rect.y, 1f, height), border);

            // One knob per interior boundary (n entries = n-1 knobs); the dragged one is highlighted.
            for (int i = 1; i < _entries.Count; i++)
            {
                Rect knob = KnobRect(i, width);
                knob = new Rect(rect.x + knob.x, rect.y + knob.y, knob.width, knob.height);
                FillRect(painter, new Rect(knob.x - 1f, knob.y - 1f, knob.width + 2f, knob.height + 2f), new Color(0f, 0f, 0f, 0.7f));
                FillRect(painter, knob, _dragKnobIndex == i ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f));
            }
        }

        private static void FillRect(Painter2D painter, Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.x, rect.y));
            painter.LineTo(new Vector2(rect.xMax, rect.y));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.x, rect.yMax));
            painter.ClosePath();
            painter.Fill(FillRule.NonZero);
        }

        /// <summary>
        /// Dark diagonal hatch over <paramref name="region"/> (non-cancellable phases). Segments are clipped to
        /// the region rect manually (Liang-Barsky) because <see cref="Painter2D"/> has no clip API.
        /// </summary>
        private static void PaintHatch(Painter2D painter, Rect region)
        {
            painter.strokeColor = new Color(0f, 0f, 0f, 0.45f);
            painter.lineWidth = 1f;

            float h = region.height;
            for (float x = -h; x < region.width; x += HatchSpacing)
            {
                var a = new Vector2(region.x + x, region.y + h);
                var b = new Vector2(region.x + x + h, region.y);

                if (!ClipSegmentToRect(a, b, region, out Vector2 ca, out Vector2 cb))
                    continue;

                painter.BeginPath();
                painter.MoveTo(ca);
                painter.LineTo(cb);
                painter.Stroke();
            }
        }

        /// <summary>Liang-Barsky clip of segment a→b against <paramref name="rect"/>.</summary>
        private static bool ClipSegmentToRect(Vector2 a, Vector2 b, Rect rect, out Vector2 clippedA, out Vector2 clippedB)
        {
            clippedA = a;
            clippedB = b;

            float t0 = 0f;
            float t1 = 1f;
            Vector2 d = b - a;

            if (!ClipEdge(-d.x, a.x - rect.xMin, ref t0, ref t1)) return false;
            if (!ClipEdge(d.x, rect.xMax - a.x, ref t0, ref t1)) return false;
            if (!ClipEdge(-d.y, a.y - rect.yMin, ref t0, ref t1)) return false;
            if (!ClipEdge(d.y, rect.yMax - a.y, ref t0, ref t1)) return false;

            clippedB = a + d * t1;
            clippedA = a + d * t0;
            return true;
        }

        private static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (p == 0f)
                return q >= 0f; // parallel to the edge: inside only if q >= 0

            float t = q / p;
            if (p < 0f)
            {
                if (t > t1) return false;
                if (t > t0) t0 = t;
            }
            else
            {
                if (t < t0) return false;
                if (t < t1) t1 = t;
            }

            return true;
        }

        /// <summary>
        /// Fixed color per phase type (a key keeps its region color across reorderings); hash-based fallback for
        /// any future enum value.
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

        /// <summary>
        /// The painted slider strip. ⚠️ On 6000.7.0b2 <c>VisualElement.GenerateVisualContent</c> is no longer a
        /// virtual method but a public <c>Action&lt;MeshGenerationContext&gt;</c> property named
        /// <c>generateVisualContent</c> — so the paint callback is hooked here instead of overridden.
        /// </summary>
        private sealed class SliderStrip : VisualElement
        {
            private readonly StatePhaseTimelineElement _owner;

            public SliderStrip(StatePhaseTimelineElement owner)
            {
                _owner = owner;
                generateVisualContent += Paint;
            }

            private void Paint(MeshGenerationContext mgc)
            {
                _owner.Paint(mgc);
            }
        }

        /// <summary>
        /// One manipulator on the slider strip: knob hit-test + drag (left button on a knob) and double-click region
        /// split (clickCount >= 2 inside the slider). Stops propagation on knob hits only, so inspector scrolling is
        /// unaffected elsewhere; captures the pointer while dragging.
        /// </summary>
        private sealed class KnobManipulator : PointerManipulator
        {
            private readonly StatePhaseTimelineElement _owner;

            public KnobManipulator(StatePhaseTimelineElement owner)
            {
                _owner = owner;
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(OnPointerDown);
                target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
                target.RegisterCallback<PointerUpEvent>(OnPointerUp);
                target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
                target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
                target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
                target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
            }

            private void OnPointerDown(PointerDownEvent evt)
            {
                if (evt.button != 0 || !_owner.Editable)
                    return;

                Vector2 local = evt.localPosition;
                int hit = _owner.KnobAt(local);

                if (hit >= 0)
                {
                    _owner._dragKnobIndex = hit;
                    target.CapturePointer(evt.pointerId);
                    _owner.ApplyKnobDrag(hit, local);
                    evt.StopPropagation();
                }
                else if (_owner.SliderContains(local) && evt.clickCount >= 2)
                {
                    _owner.TrySplitRegionAt(local);
                    evt.StopPropagation();
                }
            }

            private void OnPointerMove(PointerMoveEvent evt)
            {
                if (_owner._dragKnobIndex >= 0 && target.HasPointerCapture(evt.pointerId))
                {
                    _owner.ApplyKnobDrag(_owner._dragKnobIndex, evt.localPosition);
                    evt.StopPropagation();
                }
                else
                {
                    // Hover tooltip on knobs.
                    int hit = _owner.KnobAt(evt.localPosition);
                    _owner._slider.tooltip = hit >= 0 ? _owner.KnobTooltip(hit) : null;
                }
            }

            private void OnPointerUp(PointerUpEvent evt)
            {
                if (_owner._dragKnobIndex < 0)
                    return;

                _owner._dragKnobIndex = -1;
                if (target.HasPointerCapture(evt.pointerId))
                    target.ReleasePointer(evt.pointerId);
                evt.StopPropagation();
            }

            private void OnPointerCaptureOut(PointerCaptureOutEvent evt)
            {
                _owner._dragKnobIndex = -1;
            }
        }
    }
}

#endif
