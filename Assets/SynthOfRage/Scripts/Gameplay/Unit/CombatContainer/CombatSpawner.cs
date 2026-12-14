using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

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
        [FormerlySerializedAs("enemyPrefabs")]
        [Header("Spawn Sequence")]
        [SerializeField] private List<GameObject> _enemyPrefabs = new();
        [FormerlySerializedAs("spawnInterval")] [SerializeField, Min(0f)] private float _spawnInterval = 1f;
        [FormerlySerializedAs("spawnPoint")] [SerializeField] private Transform _spawnPoint;
        [FormerlySerializedAs("spawnedEnemiesParent")]
        [Tooltip("Optional parent for spawned enemies. If empty, DynamicInstances is searched.")]
        [SerializeField] private Transform _spawnedEnemiesParent;

        private readonly List<GameObject> _livingEnemies = new();
        private int _nextEnemyIndex;
        private float _spawnTimer;
        private bool _waveActive;

        public bool IsActive => _waveActive;
        public bool IsCompleted =>
            _waveActive &&
            _nextEnemyIndex >= (_enemyPrefabs != null ? _enemyPrefabs.Count : 0) &&
            _livingEnemies.Count == 0;

        public int SpawnedCount => _nextEnemyIndex;
        public int TotalCount => _enemyPrefabs != null ? _enemyPrefabs.Count : 0;
        public int LivingCount => _livingEnemies.Count;

        private void Awake()
        {
            if (_spawnPoint == null)
                _spawnPoint = transform;

            if (_spawnedEnemiesParent == null)
            {
                GameObject dynamicContainer = GameObject.FindGameObjectWithTag("DynamicInstances");
                if (dynamicContainer != null)
                    _spawnedEnemiesParent = dynamicContainer.transform;
            }
        }

        private void FixedUpdate()
        {
            if (!_waveActive)
                return;

            RefreshLivingEnemies();

            if (_nextEnemyIndex >= TotalCount)
                return;

            _spawnTimer -= Time.fixedDeltaTime;
            if (_spawnTimer <= 0f)
                SpawnNextEnemy();
        }

        public void BeginWave()
        {
            ResetRuntimeState();
            _waveActive = true;

            // The first enemy is spawned on the next fixed tick.
            _spawnTimer = 0f;
        }

        public void StopWave()
        {
            _waveActive = false;
        }

        public void ResetSpawner()
        {
            _waveActive = false;
            ResetRuntimeState();
        }

        private void ResetRuntimeState()
        {
            _nextEnemyIndex = 0;
            _spawnTimer = 0f;
            _livingEnemies.Clear();
        }

        /// <summary>
        /// Spawns one configured prefab on demand, using this spawner's spawn point,
        /// rotation and parent. This one-shot spawn is independent from arena wave tracking.
        /// </summary>
        public GameObject SpawnEnemy(GameObject prefab)
        {
            if (prefab == null)
                return null;

            Transform point = _spawnPoint != null ? _spawnPoint : transform;
            GameObject instance = Instantiate(prefab, point.position, point.rotation, _spawnedEnemiesParent);

            return instance;
        }

        private void SpawnNextEnemy()
        {
            if (_enemyPrefabs == null || _nextEnemyIndex >= _enemyPrefabs.Count)
                return;

            GameObject prefab = _enemyPrefabs[_nextEnemyIndex++];
            GameObject instance = SpawnEnemy(prefab);
            if (instance != null)
                _livingEnemies.Add(instance);

            _spawnTimer = _spawnInterval;
            RefreshLivingEnemies();
        }

        private void RefreshLivingEnemies()
        {
            for (int i = _livingEnemies.Count - 1; i >= 0; i--)
            {
                GameObject enemy = _livingEnemies[i];
                if (enemy == null || !enemy.activeInHierarchy)
                    _livingEnemies.RemoveAt(i);
            }
        }

        [FormerlySerializedAs("showGizmos")]
        [Header("Debug Gizmos")]
        [SerializeField] private bool _showGizmos = true;
        [FormerlySerializedAs("gizmoRadius")] [SerializeField, Min(0.01f)] private float _gizmoRadius = 0.3f;
        [FormerlySerializedAs("forwardLength")] [SerializeField, Min(0f)] private float _forwardLength = 0.8f;
        [FormerlySerializedAs("gizmoColor")] [SerializeField] private Color _gizmoColor = new Color(1f, 0.55f, 0.12f, 1f);

        private void OnDrawGizmos()
        {
            if (!_showGizmos)
                return;

            Transform point = _spawnPoint != null ? _spawnPoint : transform;
            Vector3 position = point.position;
            Vector3 forward = point.forward;

            Color previousColor = Gizmos.color;
            Matrix4x4 previousMatrix = Gizmos.matrix;

            Gizmos.color = _gizmoColor;
            Gizmos.matrix = Matrix4x4.identity;

            // Spawn position.
            Gizmos.DrawWireSphere(position, _gizmoRadius);
            Gizmos.DrawSphere(position, _gizmoRadius * 0.18f);

            // Spawn orientation.
            Vector3 tip = position + forward * _forwardLength;
            Gizmos.DrawLine(position, tip);

            float arrowSize = _gizmoRadius * 0.55f;
            Vector3 back = -forward * arrowSize;
            Vector3 side = point.right * arrowSize * 0.65f;
            Gizmos.DrawLine(tip, tip + back + side);
            Gizmos.DrawLine(tip, tip + back - side);

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;

#if UNITY_EDITOR
            UnityEditor.Handles.color = _gizmoColor;
            string label = $"Spawner ({TotalCount} enemies)";
            UnityEditor.Handles.Label(position + Vector3.up * (_gizmoRadius + 0.12f), label);
            UnityEditor.Handles.color = previousColor;
#endif
        }

        private void OnDisable()
        {
            _waveActive = false;
        }
    }
}