#if UNITY_EDITOR
using SynthOfRage.Scripts.Gameplay.Combat;
using SynthOfRage.Scripts.Gameplay.Unit.CombatContainer;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Combat.Editor
{
    [CustomEditor(typeof(CombatContainer))]
    public sealed class CombatContainerEditor : UnityEditor.Editor
    {
        private static readonly Color ActiveColor = new Color(0.20f, 0.72f, 0.48f);
        private static readonly Color CompleteColor = new Color(0.28f, 0.58f, 0.86f);
        private static readonly Color PendingColor = new Color(0.42f, 0.44f, 0.48f);

        private CombatContainer Combat => (CombatContainer)target;
        private SerializedProperty wavesProperty;
        private bool[] waveFoldouts = new bool[0];

        private void OnEnable()
        {
            wavesProperty = serializedObject.FindProperty("waves");
            EditorApplication.update += RepaintWhilePlaying;
        }

        private void OnDisable()
        {
            EditorApplication.update -= RepaintWhilePlaying;
        }

        private void RepaintWhilePlaying()
        {
            if (Application.isPlaying)
                Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawPropertiesExcluding(serializedObject, "m_Script", "wavesProperty", "waves");
            EditorGUILayout.Space(8f);

            DrawWavesSection();

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(10f);
            DrawCombatDebug();
        }

        private void DrawWavesSection()
        {
            EditorGUILayout.LabelField("WAVE OVERVIEW", EditorStyles.boldLabel);
            EditorGUILayout.Space(3f);

            if (wavesProperty == null)
            {
                EditorGUILayout.HelpBox("Unable to find the waves list.", MessageType.Warning);
                return;
            }

            EnsureFoldoutCapacity(wavesProperty.arraySize);

            if (wavesProperty.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "No waves configured. This encounter will stay active until ActivateFight(false) is called.",
                    MessageType.Info);
            }

            for (int i = 0; i < wavesProperty.arraySize; i++)
                DrawWaveCard(i);

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("+ Add Wave", GUILayout.Width(110f), GUILayout.Height(24f)))
                {
                    int newIndex = wavesProperty.arraySize;
                    wavesProperty.InsertArrayElementAtIndex(newIndex);
                    SerializedProperty newWave = wavesProperty.GetArrayElementAtIndex(newIndex);
                    newWave.FindPropertyRelative("displayName").stringValue = $"Wave {newIndex + 1}";
                    newWave.FindPropertyRelative("spawners").arraySize = 0;
                    waveFoldouts = ResizeFoldouts(waveFoldouts, wavesProperty.arraySize);
                    waveFoldouts[newIndex] = true;
                }
            }
        }

        private void DrawWaveCard(int index)
        {
            SerializedProperty wave = wavesProperty.GetArrayElementAtIndex(index);
            SerializedProperty nameProperty = wave.FindPropertyRelative("displayName");
            SerializedProperty spawnersProperty = wave.FindPropertyRelative("spawners");

            string waveName = string.IsNullOrWhiteSpace(nameProperty.stringValue)
                ? $"Wave {index + 1}"
                : nameProperty.stringValue;

            GetWaveVisualState(index, out string status, out Color statusColor);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                Rect headerRect = GUILayoutUtility.GetRect(1f, 25f, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(
                    new Rect(headerRect.x, headerRect.y, 3f, headerRect.height),
                    statusColor);

                Rect foldoutRect = new Rect(
                    headerRect.x + 8f, headerRect.y,
                    headerRect.width - 95f, headerRect.height);

                waveFoldouts[index] = EditorGUI.Foldout(
                    foldoutRect, waveFoldouts[index],
                    $"{index + 1:00}  {waveName}", true, EditorStyles.boldLabel);

                Rect statusRect = new Rect(
                    headerRect.xMax - 82f, headerRect.y + 3f,
                    78f, headerRect.height - 6f);

                var statusStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = statusColor }
                };
                GUI.Label(statusRect, status, statusStyle);

                if (waveFoldouts[index])
                {
                    EditorGUILayout.Space(3f);
                    EditorGUILayout.PropertyField(nameProperty, new GUIContent("Wave Name"));

                    if (spawnersProperty != null)
                    {
                        EditorGUILayout.PropertyField(
                            spawnersProperty,
                            new GUIContent("Spawners"),
                            true);

                        if (Application.isPlaying)
                            DrawSpawnerRuntimeInfo(spawnersProperty);
                    }

                    EditorGUILayout.Space(2f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Remove Wave", EditorStyles.miniButton, GUILayout.Width(90f)))
                        {
                            wavesProperty.DeleteArrayElementAtIndex(index);
                            waveFoldouts = ResizeFoldouts(waveFoldouts, wavesProperty.arraySize);
                            return;
                        }
                    }
                }
            }
        }

        private void DrawSpawnerRuntimeInfo(SerializedProperty spawnersProperty)
        {
            for (int i = 0; i < spawnersProperty.arraySize; i++)
            {
                CombatSpawner spawner =
                    spawnersProperty.GetArrayElementAtIndex(i).objectReferenceValue as CombatSpawner;

                if (spawner == null)
                    continue;

                int total = spawner.TotalCount;
                int spawned = spawner.SpawnedCount;
                int living = spawner.LivingCount;
                float progress = total > 0 ? Mathf.Clamp01((float)spawned / total) : 0f;

                Rect rect = GUILayoutUtility.GetRect(1f, 16f, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(
                    rect,
                    progress,
                    $"{spawner.name}   {spawned}/{total} spawned   •   {living} alive");
            }
        }

        private void DrawCombatDebug()
        {
            EditorGUILayout.LabelField("COMBAT TEST PANEL", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Runtime State", EditorStyles.miniLabel, GUILayout.Width(90f));
                    GUILayout.FlexibleSpace();

                    Color previous = GUI.color;
                    GUI.color = GetStateColor(Combat.State);
                    GUILayout.Label(Combat.State.ToString().ToUpperInvariant(), EditorStyles.boldLabel);
                    GUI.color = previous;
                }

                int currentWave = Combat.CurrentWaveIndex;
                string currentWaveLabel = currentWave >= 0 && currentWave < Combat.WaveCount
                    ? $"{currentWave + 1} / {Combat.WaveCount}"
                    : "—";

                EditorGUILayout.LabelField("Current Wave", currentWaveLabel);
                EditorGUILayout.LabelField("Total Waves", Combat.WaveCount.ToString());

                if (!Application.isPlaying)
                {
                    EditorGUILayout.HelpBox(
                        "Enter Play Mode to test this encounter. The buttons below call the real " +
                        "ActivateFight(true/false) lifecycle.",
                        MessageType.Info);
                    return;
                }

                EditorGUILayout.Space(6f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(Combat.IsFightActive))
                    {
                        if (GUILayout.Button("▶  START COMBAT", GUILayout.Height(32f)))
                            Combat.ActivateFight(true);
                    }

                    using (new EditorGUI.DisabledScope(!Combat.IsFightActive))
                    {
                        if (GUILayout.Button("■  END COMBAT", GUILayout.Height(32f)))
                            Combat.ActivateFight(false);
                    }
                }
            }
        }

        private void GetWaveVisualState(int index, out string label, out Color color)
        {
            if (!Application.isPlaying)
            {
                label = "READY";
                color = PendingColor;
                return;
            }

            if (Combat.State == CombatContainer.FightState.Completed ||
                index < Combat.CurrentWaveIndex)
            {
                label = "CLEARED";
                color = CompleteColor;
            }
            else if (index == Combat.CurrentWaveIndex &&
                     Combat.State == CombatContainer.FightState.Active)
            {
                label = "ACTIVE";
                color = ActiveColor;
            }
            else if (index == Combat.CurrentWaveIndex &&
                     Combat.State == CombatContainer.FightState.Ending)
            {
                label = "ENDING";
                color = PendingColor;
            }
            else
            {
                label = "PENDING";
                color = PendingColor;
            }
        }

        private static Color GetStateColor(CombatContainer.FightState state)
        {
            switch (state)
            {
                case CombatContainer.FightState.Active:
                    return ActiveColor;
                case CombatContainer.FightState.Completed:
                    return CompleteColor;
                case CombatContainer.FightState.Starting:
                case CombatContainer.FightState.Ending:
                    return new Color(0.88f, 0.62f, 0.22f);
                default:
                    return PendingColor;
            }
        }

        private void EnsureFoldoutCapacity(int count)
        {
            if (waveFoldouts.Length != count)
                waveFoldouts = ResizeFoldouts(waveFoldouts, count);
        }

        private static bool[] ResizeFoldouts(bool[] source, int count)
        {
            bool[] resized = new bool[count];
            if (source != null)
                System.Array.Copy(source, resized, Mathf.Min(source.Length, count));
            return resized;
        }
    }
}
#endif
