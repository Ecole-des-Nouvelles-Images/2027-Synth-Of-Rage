#if UNITY_EDITOR

using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.PropertyDrawers
{
    /// <summary>
    /// Draws the decorated property only when the sibling bool referenced by <see cref="ShowIfAttribute"/>
    /// is true; otherwise the property takes no space in the inspector. Shared by every state SO that
    /// gates a set of fields behind a toggle (e.g. rhythm-inherited effects on attack states).
    /// </summary>
    [CustomPropertyDrawer(typeof(ShowIfAttribute))]
    public class ShowIfPropertyDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return IsVisible(property) ? EditorGUI.GetPropertyHeight(property, label) : 0f;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!IsVisible(property))
                return;

            EditorGUI.PropertyField(position, property, label, true);
        }

        // Instance method on purpose: 'attribute' is an instance property inherited from PropertyDrawer.
        private bool IsVisible(SerializedProperty property)
        {
            if (attribute is not ShowIfAttribute showIf)
                return true;

            SerializedProperty condition = FindSiblingProperty(property, showIf.ConditionField);

            // Missing or non-bool condition field: keep the property visible rather than silently hiding data.
            if (condition == null || condition.propertyType != SerializedPropertyType.Boolean)
                return true;

            return condition.boolValue;
        }

        /// <summary>
        /// Resolves a sibling of the decorated property by replacing the last path segment, so the
        /// attribute also works on fields nested inside serializable classes or array elements
        /// (e.g. <c>items.Array.data[0]._boostedDamage</c> -> <c>items.Array.data[0]._flag</c>).
        /// </summary>
        private static SerializedProperty FindSiblingProperty(SerializedProperty property, string fieldName)
        {
            string path = property.propertyPath;
            int lastDot = path.LastIndexOf('.');
            string siblingPath = lastDot < 0 ? fieldName : path.Substring(0, lastDot + 1) + fieldName;
            return property.serializedObject.FindProperty(siblingPath);
        }
    }
}

#endif
