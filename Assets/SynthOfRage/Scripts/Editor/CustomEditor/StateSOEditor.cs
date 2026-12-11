#if UNITY_EDITOR

using SynthOfRage.Scripts.Editor.UTK;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.CustomEditor
{
    /// <summary>
    /// Inspector shared by every <see cref="StateSO"/> asset — and, via <c>editorForChildClasses</c>, every derived
    /// state (melee, movement, ...).<br/>
    /// When <see cref="StateSO.DatalessState">DatalessState</see> is on, only that toggle stays visible: every other property, including fields
    /// declared in derived classes, is hidden. The toggle itself always stays drawn so a dataless state can
    /// be turned back off.<br/>
    /// The "CanBeCancellable" field is an auto-synced display mirror (checked iff at least one phase interval is
    /// cancellable) — see the sync in <see cref="StateSOInspectorBuilder"/>. It is read-only while the phase rows
    /// drive cancellability, and editable for open-ended states (dataless or no phase rows), where the flag applies
    /// to every frame.<br/>
    /// The whole inspector is UI Toolkit, built by <see cref="StateSOInspectorBuilder"/> from
    /// <c>UTK/Editor/StateSOInspector.uxml</c>: disabled script field, dataless toggle, blank-state HelpBox,
    /// the phase dictionary (default IMGUI rendering inside an <c>IMGUIContainer</c>), the custom phase timeline,
    /// and one bound <c>PropertyField</c> per remaining property with <c>[ReadOnly]</c>/<c>[ShowIf]</c> applied by
    /// <c>UXMLAttributes</c>.
    /// </summary>
    [UnityEditor.CustomEditor(typeof(StateSO), true)]
    public class StateSOEditor : UnityEditor.Editor
    {
        /// <summary>Builds the UI Toolkit inspector root via <see cref="StateSOInspectorBuilder"/>.</summary>
        public override VisualElement CreateInspectorGUI()
        {
            return StateSOInspectorBuilder.Build(serializedObject, target);
        }
    }
}

#endif
