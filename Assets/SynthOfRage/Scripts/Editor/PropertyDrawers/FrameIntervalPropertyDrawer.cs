#if UNITY_EDITOR

using SynthOfRage.Scripts.Editor.UTK;
using SynthOfRage.Scripts.Gameplay.Common.Phase;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.PropertyDrawers
{
    /// <summary>
    /// IMGUI drawer for the <see cref="FrameInterval"/> value rows of the <c>StatePhases._sequence</c> dictionary.
    /// The dictionary itself is drawn by Unity's native dictionary drawer inside an <c>IMGUIContainer</c>
    /// (see <c>StateSOInspectorBuilder.MountPhases</c>), so this drawer fires for each value row: one inline
    /// Start / End / Cancellable line.<br/>
    /// Clamping — a region may never collapse to zero span (e.g. (0,0)): its <c>FrameSpan</c> would be 0 and the
    /// runtime soft-lock warning would treat the state as open-ended. Start is clamped to
    /// [<see cref="StatePhasePropertyHelper.StartLowerBound"/> … End - 1] (0 for the first sorted entry, previous
    /// sorted entry's End + 1 afterwards), End is clamped to Start + 1.<br/>
    /// The Cancellable toggle is greyed while the owning state's master switch <c>CanBeCancellable</c> is off.
    /// All reads/writes go through serialized property paths only (the row is recovered from
    /// <c>propertyPath</c>, no reflection walk over the object graph).
    /// </summary>
    /// <remarks>⚠️ Editor-only: the whole file is guarded by <c>#if UNITY_EDITOR</c>.</remarks>
    [CustomPropertyDrawer(typeof(FrameInterval))]
    public class FrameIntervalPropertyDrawer : PropertyDrawer
    {
        /// <summary>Width of the Start/End/Cancellable labels inside a dictionary row.</summary>
        private const float LabelWidth = 52f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty startProp = property.FindPropertyRelative("Start");
            SerializedProperty endProp = property.FindPropertyRelative("End");
            SerializedProperty cancellableProp = property.FindPropertyRelative("Cancellable");

            EditorGUI.BeginProperty(position, label, property);

            Rect row = position;
            row.height = EditorGUIUtility.singleLineHeight;
            float third = row.width / 3f;
            var startRect = new Rect(row.x, row.y, third, row.height);
            var endRect = new Rect(row.x + third, row.y, third, row.height);
            var cancellableRect = new Rect(row.x + 2f * third, row.y, third, row.height);

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = LabelWidth;

            SerializedProperty rowProp = StatePhasePropertyHelper.RowFromValueProperty(property);
            int startLower = rowProp != null ? StatePhasePropertyHelper.StartLowerBound(rowProp) : 0;

            SerializedProperty master = StatePhasePropertyHelper.ResolveCanBeCancellable(property.serializedObject);
            bool masterOn = master == null || master.boolValue;

            EditorGUI.BeginChangeCheck();
            int newStart = EditorGUI.IntField(startRect, "Start", startProp.intValue);
            int newEnd = EditorGUI.IntField(endRect, "End", endProp.intValue);
            bool newCancellable;
            using (new EditorGUI.DisabledScope(!masterOn)) // greyed while the master switch is off
                newCancellable = EditorGUI.Toggle(cancellableRect, "Cancellable", cancellableProp.boolValue);
            bool changed = EditorGUI.EndChangeCheck();

            EditorGUIUtility.labelWidth = previousLabelWidth;

            if (changed)
            {
                // Min span of 1 frame on the edited row: Start <= End - 1 and End >= Start + 1.
                int clampedStart = Mathf.Clamp(newStart, startLower, Mathf.Max(newEnd - 1, startLower));
                int clampedEnd = Mathf.Max(newEnd, clampedStart + 1);

                Undo.RecordObject(property.serializedObject.targetObject, "Edit Frame Interval");
                startProp.intValue = clampedStart;
                endProp.intValue = clampedEnd;
                cancellableProp.boolValue = newCancellable;
            }

            EditorGUI.EndProperty();
        }
    }
}

#endif
