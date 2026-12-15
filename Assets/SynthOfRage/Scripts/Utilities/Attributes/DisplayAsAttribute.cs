using UnityEngine;

namespace SynthOfRage.Scripts.Utilities.Attributes
{
    /// <summary>
    /// Draws the field as usual, plus a custom text shown <b>below it in smaller, grey letters</b> (see DisplayAsDrawer).<br/>
    /// The text may contain a <c>{0}</c> placeholder (with optional format, e.g. <c>{0:0.##}</c>) which the drawer
    /// replaces with the field's <b>live</b> value — multiplied by <see cref="ValueScale"/> first, so e.g. a frames field
    /// can display its seconds equivalent and stay in sync when the value changes in the inspector:<br/>
    /// <c>[DisplayAs("({0:0.##} seconds)", ValueScale = 1f / 60f)]</c><br/>
    /// (An interpolated <c>$""</c> string can't be used here: attribute arguments must be compile-time constants and
    /// this project targets C# 9 — the {0} placeholder is the runtime equivalent.)
    /// </summary>
    public class DisplayAsAttribute : PropertyAttribute
    {
        /// <summary>The text displayed below the field. <c>{0}</c> (optionally formatted, e.g. <c>{0:0.##}</c>) is replaced with the field's live value.</summary>
        public readonly string Text;

        /// <summary>Multiplies the field's numeric value before it is injected into <see cref="Text"/>'s <c>{0}</c> placeholder. Default 1 = raw value.</summary>
        public float ValueScale = 1f;

        public DisplayAsAttribute(string text)
        {
            Text = text;
        }
    }
}
