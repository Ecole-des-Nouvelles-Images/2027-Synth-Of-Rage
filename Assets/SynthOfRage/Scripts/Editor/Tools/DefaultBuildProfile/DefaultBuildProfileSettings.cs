#if UNITY_EDITOR

using System.IO;
using SynthOfRage.Scripts.Debug;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor.Tools.DefaultBuildProfile
{
    /// <summary>
    /// Team-wide default build profile. The asset is created on first selection and should be versioned.
    /// </summary>
    public sealed class DefaultBuildProfileSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/SynthOfRage/Settings/Build/DefaultBuildProfileSettings.asset";

        [SerializeField] private BuildProfile _defaultProfile;

        public BuildProfile DefaultProfile => _defaultProfile;

        public static DefaultBuildProfileSettings Load()
        {
            return AssetDatabase.LoadAssetAtPath<DefaultBuildProfileSettings>(AssetPath);
        }

        public static void SaveDefaultProfile(BuildProfile profile)
        {
            DefaultBuildProfileSettings settings = Load();

            // Selecting "None" must not create an empty settings asset.
            if (!settings && !profile)
            {
                Log.Info("Default build profile set to None. Startup activation is disabled.");
                return;
            }

            if (!settings)
                settings = CreateSettingsAsset();

            settings._defaultProfile = profile;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);

            Log.Info(profile == null ? "Default build profile set to None. Startup activation is disabled." : $"Default build profile set to '{profile.name}'. It will be applied on the next Editor start.", settings);
        }

        private static DefaultBuildProfileSettings CreateSettingsAsset()
        {
            string directory = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                AssetDatabase.Refresh();
            }

            DefaultBuildProfileSettings settings = CreateInstance<DefaultBuildProfileSettings>();
            settings.name = "TeamDefaultBuildProfileSettings";
            AssetDatabase.CreateAsset(settings, AssetPath);
            return settings;
        }
    }
}

#endif
