#if UNITY_EDITOR

using _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem.CameraShakes;
using UnityEditor;

namespace SynthOfRage.Scripts.Editor.CustomEditor
{
    [UnityEditor.CustomEditor(typeof(CameraShakeTrigger))]
    public class CameraShakeTriggerEditor : UnityEditor.Editor
    {
        private SerializedProperty _preset;
        private SerializedProperty _targetTag;
        private SerializedProperty _playOnce;
        private SerializedProperty _directionMode;
        private SerializedProperty _customDirection;
        private SerializedProperty _directionOrigin;

        private void OnEnable()
        {
            _preset = serializedObject.FindProperty("preset");
            _targetTag = serializedObject.FindProperty("targetTag");
            _playOnce = serializedObject.FindProperty("playOnce");
            _directionMode = serializedObject.FindProperty("directionMode");
            _customDirection = serializedObject.FindProperty("customDirection");
            _directionOrigin = serializedObject.FindProperty("directionOrigin");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Shake", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_preset);

            EditorGUILayout.Space(8f);

            EditorGUILayout.LabelField("Trigger", EditorStyles.boldLabel);
            _targetTag.stringValue = EditorGUILayout.TagField("Target Tag", _targetTag.stringValue);
            EditorGUILayout.PropertyField(_playOnce);

            EditorGUILayout.Space(8f);

            EditorGUILayout.LabelField("Direction", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_directionMode);

            CameraShakeTrigger.DirectionMode mode = (CameraShakeTrigger.DirectionMode)_directionMode.enumValueIndex;

            switch (mode)
            {
                case CameraShakeTrigger.DirectionMode.Custom:
                    EditorGUILayout.PropertyField(_customDirection);
                    break;

                case CameraShakeTrigger.DirectionMode.TowardTarget:
                case CameraShakeTrigger.DirectionMode.TowardSource:
                    EditorGUILayout.PropertyField(_directionOrigin);
                    break;
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}

#endif
