#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.Tools.DefaultBuildProfile
{
    /// <summary>
    /// Shows the team default selector and applies the saved profile once per Editor session.
    /// Changing the default deliberately does not activate it immediately.
    /// </summary>
    public sealed class DefaultBuildProfileSetter : EditorWindow
    {
        private const string WindowTitle = "Set default Build Profile";
        private const string MenuPath = DebugUtils.MenuRoot + "Utils/" + WindowTitle;
        private const string SessionKey = "SynthOfRage.TeamDefaultBuildProfile.Applied";

        [InitializeOnLoadMethod]
        private static void InitializeStartup()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            EditorApplication.delayCall += ApplyTeamDefault;
        }

        [MenuItem(MenuPath)]
        private static void OpenSelectorWindow()
        {
            DefaultBuildProfileSetter window = GetWindow<DefaultBuildProfileSetter>(true, WindowTitle);
            window.minSize = new Vector2(280f, 120f);
            window.position = new Rect(window.position.x, window.position.y, 320f, 150f);
            window.ShowUtility();
            window.Focus();
        }

        private void OnGUI()
        {
            List<BuildProfile> profiles = FindProjectBuildProfiles();
            DefaultBuildProfileSettings settings = DefaultBuildProfileSettings.Load();
            BuildProfile currentProfile = settings ? settings.DefaultProfile : null;

            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox(
                "Changing the default does not switch the active profile. The selected profile will be applied on the next Editor start.",
                MessageType.Info);
            EditorGUILayout.Space(4f);

            if (profiles.Count == 0)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.LabelField("No build profile found");
                }
                return;
            }

            string[] options = new string[profiles.Count + 1];
            options[0] = "None";
            int selectedIndex = 0;

            for (int index = 0; index < profiles.Count; index++)
            {
                options[index + 1] = profiles[index].name;
                if (profiles[index] == currentProfile)
                    selectedIndex = index + 1;
            }

            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Default profile", selectedIndex, options);
            if (!EditorGUI.EndChangeCheck())
                return;

            BuildProfile newDefault = newIndex == 0 ? null : profiles[newIndex - 1];
            DefaultBuildProfileSettings.SaveDefaultProfile(newDefault);
        }

        private static List<BuildProfile> FindProjectBuildProfiles()
        {
            List<BuildProfile> profiles = new List<BuildProfile>();

            foreach (string guid in AssetDatabase.FindAssets("t:BuildProfile"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    continue;

                BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (profile)
                    profiles.Add(profile);
            }

            profiles.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
            return profiles;
        }

        private static void ApplyTeamDefault()
        {
            DefaultBuildProfileSettings settings = DefaultBuildProfileSettings.Load();
            if (settings == null)
                return;

            BuildProfile defaultProfile = settings.DefaultProfile;
            if (defaultProfile == null)
            {
                Log.Info("Team default build profile startup skipped: default is None.");
                return;
            }

            BuildProfile activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile == defaultProfile)
            {
                Log.Info($"Team default build profile confirmed active on Editor start: '{defaultProfile.name}'.");
                return;
            }

            BuildProfile.SetActiveBuildProfile(defaultProfile);
            activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile == defaultProfile)
            {
                Log.Info($"Team default build profile loaded successfully on Editor start: '{defaultProfile.name}'.");
                return;
            }

            string activeProfileName = activeProfile != null ? activeProfile.name : "None";
            Log.Warn($"Team default build profile failed to load on Editor start. Expected '{defaultProfile.name}', active: '{activeProfileName}'.");
        }
    }
}

#endif
