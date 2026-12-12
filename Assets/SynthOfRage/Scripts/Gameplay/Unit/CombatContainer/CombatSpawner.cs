using System.Collections.Generic;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.CombatContainer
{
    /// <summary>
    /// One spawn point / spawn sequence belonging to a CombatContainer wave.
    /// Spawn timing and living-enemy tracking are evaluated on the fixed tick.
    /// A spawner completes only after every configured enemy has spawned and
    /// every spawned enemy has been destroyed or deactivated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatSpawner : MonoBehaviour
    {
        [Header("Spawn Sequence")]
        [SerializeField] private List<GameObject> enemyPrefabs = new();
        [SerializeField, Min(0f)] private float spawnInterval = 1f;
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Optional parent for spawned enemies. If empty, DynamicInstances is searched.")]
        [SerializeField] private Transform spawnedEnemiesParent;

        private readonly List<GameObject> livingEnemies = new();
        private int nextEnemyIndex;
        private float spawnTimer;
        private bool waveActive;

        public bool IsActive => waveActive;
        public bool IsCompleted =>
            waveActive &&
            nextEnemyIndex >= (enemyPrefabs != null ? enemyPrefabs.Count : 0) &&
            livingEnemies.Count == 0;

        public int SpawnedCount => nextEnemyIndex;
        public int TotalCount => enemyPrefabs != null ? enemyPrefabs.Count : 0;
        public int LivingCount => livingEnemies.Count;

        private void Awake()
        {
            if (spawnPoint == null)
                spawnPoint = transform;

            if (spawnedEnemiesParent == null)
            {
                GameObject dynamicContainer = GameObject.FindGameObjectWithTag("DynamicInstances");
                if (dynamicContainer != null)
                    spawnedEnemiesParent = dynamicContainer.transform;
            }
        }

        private void FixedUpdate()
        {
            if (!waveActive)
                return;

            RefreshLivingEnemies();

            if (nextEnemyIndex >= TotalCount)
                return;

            spawnTimer -= Time.fixedDeltaTime;
            if (spawnTimer <= 0f)
                SpawnNextEnemy();
        }

        public void BeginWave()
        {
            ResetRuntimeState();
            waveActive = true;

            // The first enemy is spawned on the next fixed tick.
            spawnTimer = 0f;
        }

        public void StopWave()
        {
            waveActive = false;
        }

        public void ResetSpawner()
        {
            waveActive = false;
            ResetRuntimeState();
        }

        private void ResetRuntimeState()
        {
            nextEnemyIndex = 0;
            spawnTimer = 0f;
            livingEnemies.Clear();
        }

        /// <summary>
        /// Spawns one configured prefab on demand, using this spawner's spawn point,
        /// rotation and parent. This one-shot spawn is independent from arena wave tracking.
        /// </summary>
        public GameObject SpawnEnemy(GameObject prefab)
        {
            if (prefab == null)
                return null;

            Transform point = spawnPoint != null ? spawnPoint : transform;
            GameObject instance = Instantiate(prefab, point.position, point.rotation, spawnedEnemiesParent);

            return instance;
        }

        private void SpawnNextEnemy()
        {
            if (enemyPrefabs == null || nextEnemyIndex >= enemyPrefabs.Count)
                return;

            GameObject prefab = enemyPrefabs[nextEnemyIndex++];
            GameObject instance = SpawnEnemy(prefab);
            if (instance != null)
                livingEnemies.Add(instance);

            spawnTimer = spawnInterval;
            RefreshLivingEnemies();
        }

        private void RefreshLivingEnemies()
        {
            for (int i = livingEnemies.Count - 1; i >= 0; i--)
            {
                GameObject enemy = livingEnemies[i];
                if (enemy == null || !enemy.activeInHierarchy)
                    livingEnemies.RemoveAt(i);
            }
        }

        [Header("Debug Gizmos")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField, Min(0.01f)] private float gizmoRadius = 0.3f;
        [SerializeField, Min(0f)] private float forwardLength = 0.8f;
        [SerializeField] private Color gizmoColor = new Color(1f, 0.55f, 0.12f, 1f);

        private void OnDrawGizmos()
        {
            if (!showGizmos)
                return;

            Transform point = spawnPoint != null ? spawnPoint : transform;
            Vector3 position = point.position;
            Vector3 forward = point.forward;

            Color previousColor = Gizmos.color;
            Matrix4x4 previousMatrix = Gizmos.matrix;

            Gizmos.color = gizmoColor;
            Gizmos.matrix = Matrix4x4.identity;

            // Spawn position.
            Gizmos.DrawWireSphere(position, gizmoRadius);
            Gizmos.DrawSphere(position, gizmoRadius * 0.18f);

            // Spawn orientation.
            Vector3 tip = position + forward * forwardLength;
            Gizmos.DrawLine(position, tip);

            float arrowSize = gizmoRadius * 0.55f;
            Vector3 back = -forward * arrowSize;
            Vector3 side = point.right * arrowSize * 0.65f;
            Gizmos.DrawLine(tip, tip + back + side);
            Gizmos.DrawLine(tip, tip + back - side);

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;

#if UNITY_EDITOR
            UnityEditor.Handles.color = gizmoColor;
            string label = $"Spawner ({TotalCount} enemies)";
            UnityEditor.Handles.Label(position + Vector3.up * (gizmoRadius + 0.12f), label);
            UnityEditor.Handles.color = previousColor;
#endif
        }

        private void OnDisable()
        {
            waveActive = false;
        }
    }
}