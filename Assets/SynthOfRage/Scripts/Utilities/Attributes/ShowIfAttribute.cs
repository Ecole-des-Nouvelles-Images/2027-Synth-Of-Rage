using UnityEngine;

namespace SynthOfRage.Scripts.Utilities.Attributes
{
    /// <summary>
    /// Hides the decorated property in the inspector unless the sibling bool field named
    /// <see cref="ConditionField"/> is true. Works at any nesting depth, since the drawer resolves
    /// the condition field relative to the decorated property's parent path.
    /// </summary>
    /// <example><c>[SerializeField, ShowIf(nameof(_inheritRhythmEffects))] private int _boostedDamage;</c></example>
    public class ShowIfAttribute : PropertyAttribute
    {
        public readonly string ConditionField;

        public ShowIfAttribute(string conditionField)
        {
            ConditionField = conditionField;
        }
    }
}
