#if UNITY_EDITOR

using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEditor;

namespace SynthOfRage.Scripts.Editor.CustomEditor
{
    /// <summary>
    /// Inspector shared by every <see cref="StateSO"/> asset. Thanks to editorForChildClasses, it also
    /// applies to derived states (melee, movement, ...): when "_isBlankState" is true, only that toggle
    /// stays visible and every other property — including fields declared in derived classes — is hidden.
    /// The toggle itself is always drawn so a blank state can be turned back off from the inspector.
    /// </summary>
    [UnityEditor.CustomEditor(typeof(StateSO), true)]
    public class StateSOEditor : UnityEditor.Editor
    {
        private const string ScriptProperty = "m_Script";
        private const string BlankStateProperty = "_isBlankState";

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawScriptField();

            SerializedProperty isBlankState = serializedObject.FindProperty(BlankStateProperty);

            if (isBlankState == null)
            {
                DrawDefaultInspector();
                return;
            }

            // Apply the toggle immediately: drawers drawn below (StatePhasePropertyDrawer) call
            // serializedObject.Update() mid-pass, which discards unapplied changes — without this,
            // unticking the checkbox would be silently reverted within the same GUI pass.
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(isBlankState);
            if (EditorGUI.EndChangeCheck())
                serializedObject.ApplyModifiedProperties();

            if (isBlankState.boolValue)
            {
                EditorGUILayout.HelpBox("Blank state: data should remain unused for this state !", MessageType.Warning);
            }
            else
            {
                // Draws every remaining serialized property of the actual target type, so fields
                // declared in derived classes are included too.
                DrawPropertiesExcluding(serializedObject, ScriptProperty, BlankStateProperty);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawScriptField()
        {
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(ScriptProperty));
            EditorGUI.EndDisabledGroup();
        }
    }
}

#endif
