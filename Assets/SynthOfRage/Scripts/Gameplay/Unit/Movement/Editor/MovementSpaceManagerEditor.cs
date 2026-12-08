#if UNITY_EDITOR
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.Movement.Utils
{
    [CustomEditor(typeof(MovementSpaceManager))]
    public sealed class MovementSpaceManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Loaded Scene Overview", EditorStyles.boldLabel);

            MovementSpace[] spaces = Object.FindObjectsByType<MovementSpace>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            int configured = 0;
            int readySpaces = 0;

            for (int i = 0; i < spaces.Length; i++)
            {
                MovementSpace space = spaces[i];
                if (space == null)
                    continue;

                int spaceConfigured = 0;
                for (int b = 0; b < 4; b++)
                {
                    if (MovementSpaceManagerCore.IsConfigured(space, (MovementSpace.Boundary)b))
                        spaceConfigured++;
                }

                configured += spaceConfigured;
                if (spaceConfigured > 0)
                    readySpaces++;

                EditorGUILayout.LabelField(space.name, $"{spaceConfigured} configured transition(s)");
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("MovementSpaces", spaces.Length.ToString());
            EditorGUILayout.LabelField("Configured directional transitions", configured.ToString());
            EditorGUILayout.LabelField("Spaces with transitions", readySpaces.ToString());

            EditorGUILayout.HelpBox(
                "Transitions are calculated directly at runtime from the configured bounds, " +
                "blend offsets and AnimationCurve. No LUT or Bake step is used.",
                MessageType.Info);
        }
    }
}
#endif