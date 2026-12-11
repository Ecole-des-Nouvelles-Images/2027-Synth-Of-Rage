#if UNITY_EDITOR

using System;
using System.Reflection;
using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.UTK
{
    /// <summary>
    /// Utility class that helps UTK renders property-drawers from custom attributes, that aren't supported by default in UTK.<br/>
    /// Works for: <see cref="ReadOnlyAttribute"/> and <see cref="ShowIfAttribute"/>.
    /// </summary>
    /// <remarks>
    /// ⚠️ Editor-only<br/>
    /// UTK <see cref="PropertyField"/>s do not expose <c>PropertyDrawer.attribute</c>, so the attributes are read from the target type via reflection
    /// (<see cref="MemberInfo.GetCustomAttributes(bool)"/>), walking the inheritance chain because serialized fields may be declared in base classes (e.g.
    /// <c>StateSO.CanBeCancellable</c> on a derived attack state).
    /// </remarks>
    public static class UXMLAttributes
    {
        /// <summary>
        /// Finds the attribute of type <typeparamref name="T"/> declared on the serialized field
        /// <paramref name="fieldName"/> of <paramref name="target"/>'s type (or one of its base types).
        /// </summary>
        /// <returns>The attribute, or null when the field does not exist or carries no such attribute.</returns>
        public static T FindAttribute<T>(UnityEngine.Object target, string fieldName) where T : Attribute
        {
            FieldInfo field = FindField(target != null ? target.GetType() : null, fieldName);
            if (field == null)
                return null;

            foreach (object attribute in field.GetCustomAttributes(typeof(T), false))
                return (T)attribute;

            return null;
        }

        /// <summary>
        /// Greys the field (<see cref="VisualElement.SetEnabled(bool)"/>, the UTK equivalent of
        /// <c>GUI.enabled = false</c>) and ALWAYS attaches an explanatory tooltip saying why the field is greyed
        /// out, appending the attribute's own tooltip when it carries one.
        /// </summary>
        public static void ApplyReadOnly(VisualElement field, ReadOnlyAttribute readOnlyAttribute)
        {
            if (field == null)
                return;

            field.SetEnabled(false);

            string tooltip = "[ReadOnly] This field is greyed out: it is read-only and cannot be edited from the inspector.";
            if (readOnlyAttribute != null && !string.IsNullOrEmpty(readOnlyAttribute.Tooltip))
                tooltip += " " + readOnlyAttribute.Tooltip;
            field.tooltip = tooltip;
        }

        /// <summary>
        /// Shows/hides the field named <paramref name="fieldName"/> inside <paramref name="container"/> depending on
        /// the sibling bool <paramref name="conditionFieldName"/>. The condition property is resolved as a sibling
        /// of the decorated property (last path segment replaced), through
        /// <see cref="StatePhasePropertyHelper.ResolveProperty"/>.
        /// A missing or non-bool condition keeps the field visible. Visibility is refreshed through
        /// <c>TrackPropertyValue</c> on <paramref name="container"/>, which lives and dies with the inspector.
        /// </summary>
        /// <param name="container">Element hosting the field; the tracking is registered on it so it lives and dies with the inspector.</param>
        /// <param name="serializedObject">Serialized object of the inspected target.</param>
        /// <param name="fieldName">Name of the field element inside <paramref name="container"/> (the serialized property name); also the path used to resolve the condition sibling.</param>
        /// <param name="conditionFieldName"><see cref="ShowIfAttribute.ConditionField"/> value.</param>
        public static void ApplyShowIf(VisualElement container, SerializedObject serializedObject, string fieldName, string conditionFieldName)
        {
            if (container == null || serializedObject == null || string.IsNullOrEmpty(fieldName) || string.IsNullOrEmpty(conditionFieldName))
                return;

            VisualElement field = container.Q<VisualElement>(fieldName);
            if (field == null)
                return;

            // The condition is a sibling of the decorated property (top-level fields: the condition name itself).
            string candidateName = SiblingPath(fieldName, conditionFieldName);

            SerializedProperty condition = StatePhasePropertyHelper.ResolveProperty(serializedObject, candidateName);

            // Missing or non-bool condition field: keep the field visible rather than silently hiding data.
            if (condition == null || condition.propertyType != SerializedPropertyType.Boolean)
                return;

            void UpdateVisibility()
            {
                // Re-resolve on every change so a stale property handle is never read.
                SerializedProperty current = StatePhasePropertyHelper.ResolveProperty(serializedObject, candidateName);
                bool visible = current == null || current.propertyType != SerializedPropertyType.Boolean || current.boolValue;
                field.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            container.TrackPropertyValue(condition, _ => UpdateVisibility());
            UpdateVisibility();
        }

        /// <summary>Replaces the last path segment of <paramref name="propertyPath"/> with <paramref name="siblingName"/>.</summary>
        private static string SiblingPath(string propertyPath, string siblingName)
        {
            int lastDot = propertyPath.LastIndexOf('.');
            return lastDot < 0 ? siblingName : propertyPath.Substring(0, lastDot + 1) + siblingName;
        }

        /// <summary>
        /// Finds a field on <paramref name="type"/> or one of its base types (private base fields included).
        /// </summary>
        private static FieldInfo FindField(Type type, string fieldName)
        {
            if (type == null || string.IsNullOrEmpty(fieldName))
                return null;

            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.Name == fieldName)
                        return field;
                }
            }

            return null;
        }
    }
}

#endif
