#if UNITY_EDITOR

using UnityEditor;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.UTK
{
    /// <summary>
    /// AssetDatabase loader and element-name constants for the <b>editor</b> UI Toolkit assets under
    /// <c>Assets/SynthOfRage/UTK/Editor/</c> (the runtime debug UI under <c>UTK/Debug/</c> loads through
    /// Addressables instead; editor code uses plain project paths via
    /// <see cref="AssetDatabase.LoadAssetAtPath{T}(string)"/>).<br/>
    /// </summary>
    /// <remarks>⚠️ Editor-only<br/>
    /// Compiles into <c>Assembly-CSharp-Editor</c> (no asmdefs in this project).</remarks>
    public static class UXMLEditor
    {
        /// <summary>Project path of the StateSO inspector UXML shell (<c>UTK/Editor/StateSOInspector.uxml</c>).</summary>
        public const string UxmlPath = "Assets/SynthOfRage/UTK/Editor/StateSOInspector.uxml";

        /// <summary>Project path of the StateSO inspector USS stylesheet (<c>UTK/Editor/StateSOInspector.uss</c>).</summary>
        public const string UssPath = "Assets/SynthOfRage/UTK/Editor/StateSOInspector.uss";

        /// <summary>Name of the ScrollView root element inside <see cref="UxmlPath"/> (kebab-case, per project UTK convention).</summary>
        public const string RootName = "state-so-inspector";

        /// <summary>Name of the section holding the <c>CanBeCancellable</c> field (read-only when phase-driven, editable when open-ended), placed between the dataless toggle and the phase dictionary to match the field order in <c>StateSO</c>.</summary>
        public const string SectionCancellableName = "section-cancellable";

        /// <summary>Name of the "rest" section holding one bound <see cref="UnityEditor.UIElements.PropertyField"/> per remaining serialized property.</summary>
        public const string SectionRestName = "section-rest";

        /// <summary>Name of the disabled <c>m_Script</c> <see cref="UnityEditor.UIElements.PropertyField"/>.</summary>
        public const string FieldScriptName = "field-script";

        /// <summary>Name of the <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO.DatalessState">DatalessState</see> <see cref="Toggle"/>. Bound manually in code (no <c>bindingPath</c>).</summary>
        public const string ToggleDatalessName = "toggle-dataless";

        /// <summary>Name of the blank-state warning <see cref="UnityEngine.UIElements.HelpBox"/>.</summary>
        public const string HelpBlankName = "help-blank";

        /// <summary>Name of the mount point of the phase dictionary — drawn as the default IMGUI dictionary inside an <c>IMGUIContainer</c> (this Unity build's ListView add/remove chrome is unreliable, so no custom UTK ListView here).</summary>
        public const string MountDictionaryName = "mount-dictionary";

        /// <summary>Name of the mount point of the <c>StatePhaseTimelineElement</c>.</summary>
        public const string MountTimelineName = "mount-timeline";

        /// <summary>Load the inspector <see cref="VisualTreeAsset"/> via the AssetDatabase, or null if the asset is missing.</summary>
        public static VisualTreeAsset LoadTree()
        {
            return AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
        }

        /// <summary>Load the inspector <see cref="StyleSheet"/> via the AssetDatabase, or null if the asset is missing.</summary>
        public static StyleSheet LoadStyleSheet()
        {
            return AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
        }

        /// <summary>Find a descendant element of <paramref name="root"/> by name — the editor-side mirror of <c>DebugUI.Get&lt;T&gt;</c>.</summary>
        /// <typeparam name="T">Expected <see cref="VisualElement"/> type of the named element.</typeparam>
        /// <param name="root">Root of the cloned UXML tree to search in.</param>
        /// <param name="name">UXML <c>name</c> of the element (kebab-case).</param>
        /// <returns>The element cast to <typeparamref name="T"/>, or null if absent or of another type.</returns>
        public static T Get<T>(VisualElement root, string name) where T : VisualElement
        {
            return root?.Q<T>(name);
        }
    }
}

#endif
