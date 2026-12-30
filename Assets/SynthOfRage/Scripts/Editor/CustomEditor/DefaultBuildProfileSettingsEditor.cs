#if UNITY_EDITOR

using SynthOfRage.Scripts.Editor.Tools.DefaultBuildProfile;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.CustomEditor
{
    [UnityEditor.CustomEditor(typeof(DefaultBuildProfileSettings))]
    public sealed class DefaultBuildProfileSettingsEditor : UnityEditor.Editor
    {
        private const string HelpMessage =
            "This asset stores the team-wide default build profile and should be added in source control.\n" +
            "To change the default build profile the Editor should load on startup, use the menu:\n<mark=#80808040><b>Custom</b> > <b>Utils</b> > <b>Set default Build Profile</b></mark>.\n\n" +
            "Note: Changing the default build profile does not trigger an editor profile switch.";

        public override VisualElement CreateInspectorGUI()
        {
            VisualElement root = new VisualElement();
            HelpBox helpBox = new HelpBox(HelpMessage, HelpBoxMessageType.Info);
            Label messageLabel = helpBox.Q<Label>();
            if (messageLabel != null)
                messageLabel.enableRichText = true;

            root.Add(helpBox);
            root.Add(new IMGUIContainer(base.OnInspectorGUI));
            return root;
        }
    }
}

#endif
