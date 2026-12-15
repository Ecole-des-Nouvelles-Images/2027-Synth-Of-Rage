using SynthOfRage.Scripts.Utilities.Attributes;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.PropertyDrawers
{
    /// <summary>
    /// Drawer for <see cref="DisplayAsAttribute"/>: draws the property field as-is, then the attribute's text
    /// below it in smaller, grey letters. A <c>{0}</c> placeholder in the text is formatted with the field's live
    /// value (numeric fields are scaled by <see cref="DisplayAsAttribute.ValueScale"/> first).
    /// </summary>
    [CustomPropertyDrawer(typeof(DisplayAsAttribute))]
    public partial class DisplayAsDrawer : PropertyDrawer
    {
        private const float SubTextHeight = 13f;

        [AutoStaticsCleanup] private static GUIStyle _subTextStyle;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
            => EditorGUI.GetPropertyHeight(property, label, true) + EditorGUIUtility.standardVerticalSpacing + SubTextHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            float fieldHeight = EditorGUI.GetPropertyHeight(property, label, true);
            var fieldRect = new Rect(position.x, position.y, position.width, fieldHeight);
            var textRect = new Rect(position.x, position.y + fieldHeight + EditorGUIUtility.standardVerticalSpacing, position.width, SubTextHeight);

            EditorGUI.PropertyField(fieldRect, property, label, true);

            if (attribute is DisplayAsAttribute displayAs && !string.IsNullOrEmpty(displayAs.Text))
                EditorGUI.LabelField(textRect, FormatText(displayAs, property), GetSubTextStyle());
        }

        private static GUIStyle GetSubTextStyle()
        {
            if (_subTextStyle == null)
            {
                _subTextStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    fontSize = Mathf.Max(9, EditorStyles.miniLabel.fontSize - 1),
                    normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.6f, 0.6f, 0.6f) : new Color(0.3f, 0.3f, 0.3f) }
                };
            }
            return _subTextStyle;
        }

        private static string FormatText(DisplayAsAttribute attr, SerializedProperty property)
        {
            if (attr.Text.IndexOf("{0", System.StringComparison.Ordinal) < 0)
                return attr.Text;

            try
            {
                return string.Format(attr.Text, ScaledValue(attr, property));
            }
            catch (System.FormatException)
            {
                return attr.Text;
            }
        }

        private static object ScaledValue(DisplayAsAttribute attr, SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return property.longValue * (double)attr.ValueScale;
                case SerializedPropertyType.Float:
                    return property.doubleValue * attr.ValueScale;
                case SerializedPropertyType.String:
                    return property.stringValue;
                case SerializedPropertyType.Boolean:
                    return property.boolValue;
                default:
                    return property.displayName;
            }
        }
    }
}
