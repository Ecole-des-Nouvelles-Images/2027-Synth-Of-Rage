using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common;
using SynthOfRage.Scripts.Gameplay.SO.Camera;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Unit.CombatContainer
{
    /// <summary>
    /// Scene-authored combat encounter.
    /// All runtime progression and timed work is evaluated from FixedUpdate
    /// so combat state stays synchronized with the game's physics tick.
    ///
    /// ActivateFight(true) starts the encounter.
    /// ActivateFight(false) ends/cancels it.
    /// When waves are configured, clearing the final wave ends it automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatContainer : MonoBehaviour
    {
        [Serializable]
        public sealed class CombatWave
        {
            [FormerlySerializedAs("displayName")] [SerializeField] private string _displayName = "Wave";
            [FormerlySerializedAs("spawners")] [SerializeField] private List<CombatSpawner> _spawners = new();

            public string DisplayName => _displayName;
            public IReadOnlyList<CombatSpawner> Spawners => _spawners;
        }

        public enum FightState
        {
            Inactive,
            Starting,
            Active,
            Ending,
            Completed
        }

        [FormerlySerializedAs("knotIndex")]
        [Header("Encounter Identity")]
        [SerializeField] private int _knotIndex = -1;
        [FormerlySerializedAs("combatCenter")] [SerializeField] private Transform _combatCenter;

        [FormerlySerializedAs("combatMovementSpace")]
        [Header("Movement Spaces")]
        [Tooltip("MovementSpace that defines this combat arena.")]
        [SerializeField] private MovementSpace _combatMovementSpace;
        [FormerlySerializedAs("nextMovementSpace")]
        [Tooltip("MovementSpace to use once this encounter has been completed.")]
        [SerializeField] private MovementSpace _nextMovementSpace;

        [FormerlySerializedAs("cameraPreset")]
        [Header("Camera Presentation")]
        [SerializeField] private VCameraPresetSO _cameraPreset;
        [FormerlySerializedAs("startShakePreset")] [SerializeField] private VCameraShakePresetSO _startShakePreset;
        [FormerlySerializedAs("startShakeDelay")] [SerializeField, Min(0f)] private float _startShakeDelay;
        [FormerlySerializedAs("endShakePreset")] [SerializeField] private VCameraShakePresetSO _endShakePreset;
        [FormerlySerializedAs("endShakeDelay")] [SerializeField, Min(0f)] private float _endShakeDelay;

        [FormerlySerializedAs("waves")]
        [Header("Waves")]
        [SerializeField] private List<CombatWave> _waves = new();

        [FormerlySerializedAs("objectsToEnable")]
        [Header("Combat Objects")]
        [Tooltip("Objects enabled when the fight starts.")]
        [SerializeField] private List<GameObject> _objectsToEnable = new();
        [FormerlySerializedAs("objectsToDisable")]
        [Tooltip("Objects disabled when the fight completes or is cancelled.")]
        [SerializeField] private List<GameObject> _objectsToDisable = new();

        [FormerlySerializedAs("onFightStarted")]
        [Header("Combat Events")]
        [Tooltip("Optional local callbacks invoked alongside GameplayEvents.OnCombatStart.")]
        [SerializeField] private UnityEvent _onFightStarted = new();
        [FormerlySerializedAs("onFightCompleted")]
        [Tooltip("Optional local callbacks invoked alongside GameplayEvents.OnCombatEnd.")]
        [SerializeField] private UnityEvent _onFightCompleted = new();

        [FormerlySerializedAs("logStateChanges")]
        [Header("Debug")]
        [SerializeField] private bool _logStateChanges;

        [FormerlySerializedAs("showGizmos")]
        [Header("Debug Gizmos")]
        [SerializeField] private bool _showGizmos = true;
        [FormerlySerializedAs("showCameraFrustum")] [SerializeField] private bool _showCameraFrustum = true;
        [FormerlySerializedAs("centerGizmoSize")] [SerializeField, Min(0f)] private float _centerGizmoSize = 0.5f;
        [FormerlySerializedAs("cameraGizmoSize")] [SerializeField, Min(0f)] private float _cameraGizmoSize = 0.35f;
        [FormerlySerializedAs("axisLength")] [SerializeField, Min(0f)] private float _axisLength = 1.5f;

        private FightState _state = FightState.Inactive;
        private int _currentWaveIndex = -1;
        private float _endPresentationTimer;
        private bool _pendingCompletedResult;

        public int KnotIndex => _knotIndex;
        public Transform CombatCenter => _combatCenter;
        public MovementSpace CombatMovementSpace => _combatMovementSpace;
        public MovementSpace NextMovementSpace => _nextMovementSpace;
        public VCameraPresetSO CameraPreset => _cameraPreset;
        public VCameraShakePresetSO StartShakePreset => _startShakePreset;
        public VCameraShakePresetSO EndShakePreset => _endShakePreset;
        public float StartShakeDelay => _startShakeDelay;
        public float EndShakeDelay => _endShakeDelay;
        public FightState State => _state;
        public int CurrentWaveIndex => _currentWaveIndex;
        public int WaveCount => _waves != null ? _waves.Count : 0;
        public bool IsFightActive => _state == FightState.Starting || _state == FightState.Active;

        public event Action<CombatContainer> FightStarted;
        public event Action<CombatContainer> FightCompleted;
        public event Action<CombatContainer, int> WaveStarted;
        public event Action<CombatContainer, int> WaveCompleted;

        private void FixedUpdate()
        {
            if (_state == FightState.Ending)
            {
                TickEndPresentationDelay();
                return;
            }

            if (_state != FightState.Active || _waves == null || _waves.Count == 0)
                return;

            if (_currentWaveIndex < 0 || _currentWaveIndex >= _waves.Count)
                return;

            if (IsWaveCompleted(_waves[_currentWaveIndex]))
                CompleteCurrentWave();
        }

        /// <summary>
        /// Single public entry point for starting or ending this encounter.
        /// Starting is idempotent; ending can be used to cancel an active fight.
        /// </summary>
        public void ActivateFight(bool activate = true)
        {
            if (activate)
                BeginFight();
            else
                EndFight(completed: false);
        }

        private void BeginFight()
        {
            if (_state == FightState.Starting || _state == FightState.Active)
                return;

            StopPresentationDelay();
            _currentWaveIndex = -1;
            SetState(FightState.Starting);

            SetObjectsActive(_objectsToEnable, true);

            OnCombatStart();
            _onFightStarted?.Invoke();
            FightStarted?.Invoke(this);

            EnterActiveState();
        }

        /// <summary>
        /// Publishes the global combat-start signal.
        /// </summary>
        public void OnCombatStart()
        {
            GameplayEvents.OnCombatStart?.Invoke();
        }

        /// <summary>
        /// Publishes the global combat-end signal.
        /// </summary>
        public void OnCombatEnd()
        {
            GameplayEvents.OnCombatEnd?.Invoke();
        }

        private void EnterActiveState()
        {
            SetState(FightState.Active);

            if (_waves == null || _waves.Count == 0)
                return;

            StartNextWave();
        }

        private void StartNextWave()
        {
            _currentWaveIndex++;

            if (_waves == null || _currentWaveIndex >= _waves.Count)
            {
                EndFight(completed: true);
                return;
            }

            CombatWave wave = _waves[_currentWaveIndex];
            if (wave?.Spawners != null)
            {
                for (int i = 0; i < wave.Spawners.Count; i++)
                {
                    CombatSpawner spawner = wave.Spawners[i];
                    if (spawner != null)
                        spawner.BeginWave();
                }
            }

            WaveStarted?.Invoke(this, _currentWaveIndex);
            Log($"Wave {_currentWaveIndex + 1}/{_waves.Count} started.");
        }

        private bool IsWaveCompleted(CombatWave wave)
        {
            if (wave == null || wave.Spawners == null || wave.Spawners.Count == 0)
                return true;

            for (int i = 0; i < wave.Spawners.Count; i++)
            {
                CombatSpawner spawner = wave.Spawners[i];
                if (spawner == null || !spawner.IsCompleted)
                    return false;
            }

            return true;
        }

        private void CompleteCurrentWave()
        {
            CombatWave completedWave = _waves[_currentWaveIndex];

            for (int i = 0; i < completedWave.Spawners.Count; i++)
                completedWave.Spawners[i]?.StopWave();

            WaveCompleted?.Invoke(this, _currentWaveIndex);
            Log($"Wave {_currentWaveIndex + 1}/{_waves.Count} completed.");

            StartNextWave();
        }

        private void EndFight(bool completed)
        {
            if (_state == FightState.Inactive || _state == FightState.Completed ||
                _state == FightState.Ending)
                return;

            StopPresentationDelay();
            SetState(FightState.Ending);

            StopAllSpawners();
            OnCombatEnd();

            _pendingCompletedResult = completed;
            _endPresentationTimer = Mathf.Max(0f, _endShakeDelay);

            if (_endPresentationTimer <= 0f)
                FinishFight(_pendingCompletedResult);
        }

        private void TickEndPresentationDelay()
        {
            if (_endPresentationTimer > 0f)
            {
                _endPresentationTimer -= Time.fixedDeltaTime;
                if (_endPresentationTimer > 0f)
                    return;
            }

            FinishFight(_pendingCompletedResult);
        }

        private void FinishFight(bool completed)
        {
            _endPresentationTimer = 0f;
            SetObjectsActive(_objectsToDisable, false);
            _onFightCompleted?.Invoke();

            if (completed)
            {
                SetState(FightState.Completed);
                FightCompleted?.Invoke(this);
            }
            else
            {
                SetState(FightState.Inactive);
            }

            Log(completed ? "Fight completed." : "Fight cancelled.");
        }

        private void StopAllSpawners()
        {
            if (_waves == null)
                return;

            for (int w = 0; w < _waves.Count; w++)
            {
                CombatWave wave = _waves[w];
                if (wave?.Spawners == null)
                    continue;

                for (int s = 0; s < wave.Spawners.Count; s++)
                    wave.Spawners[s]?.StopWave();
            }
        }

        private void StopPresentationDelay()
        {
            _endPresentationTimer = 0f;
            _pendingCompletedResult = false;
        }

        private static void SetObjectsActive(List<GameObject> objects, bool active)
        {
            if (objects == null)
                return;

            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null)
                    objects[i].SetActive(active);
            }
        }

        private void SetState(FightState newState)
        {
            _state = newState;
            Log($"State: {newState}");
        }

        private void Log(string message)
        {
            if (_logStateChanges)
                Debug.Log.Info($"[CombatContainer:{name}] {message}");
        }

        private void OnDisable()
        {
            StopPresentationDelay();
            StopAllSpawners();
        }

        private void OnDrawGizmos() //TODO
        {
            if (!_showGizmos)
                return;

            DrawCombatCenter();
            DrawCombatMovementSpace();
            DrawNextMovementSpace();
            DrawPresetCamera();
            DrawKnotLabel();
        }

        private void DrawCombatCenter() //TODO
        {
            if (_combatCenter == null)
                return;

            Gizmos.matrix = _combatCenter.localToWorldMatrix;
            Gizmos.DrawWireSphere(Vector3.zero, _centerGizmoSize);
            DrawAxes(Vector3.zero, Quaternion.identity, _axisLength);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void DrawCombatMovementSpace() //TODO
        {
            if (_combatMovementSpace == null)
                return;

            Transform movementSpaceTransform = _combatMovementSpace.transform;

            Gizmos.matrix = movementSpaceTransform.localToWorldMatrix;
            DrawAxes(Vector3.zero, Quaternion.identity, _axisLength);
            Gizmos.matrix = Matrix4x4.identity;

            Vector3 center = movementSpaceTransform.position;
            Vector3 right = movementSpaceTransform.right * 2f;
            Vector3 forward = movementSpaceTransform.forward * 2f;

            Vector3 p1 = center - right;
            Vector3 p2 = center + right;
            Vector3 p3 = center + right + forward;
            Vector3 p4 = center - right + forward;

            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p3);
            Gizmos.DrawLine(p3, p4);
            Gizmos.DrawLine(p4, p1);
        }

        private void DrawNextMovementSpace() //TODO
        {
            if (_nextMovementSpace == null)
                return;

            Vector3 start = _combatCenter != null ? _combatCenter.position : transform.position;
            Vector3 end = _nextMovementSpace.transform.position;

            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.2f);
        }

        private void DrawPresetCamera() //TODO
        {
            if (_combatCenter == null || _cameraPreset == null)
                return;

            Vector3 cameraPosition = _combatCenter.TransformPoint(_cameraPreset.CameraOffset);
            Quaternion cameraRotation = _combatCenter.rotation *
                                        Quaternion.Euler(_cameraPreset.CameraRotation);

            Gizmos.DrawLine(_combatCenter.position, cameraPosition);

            Gizmos.matrix = Matrix4x4.TRS(cameraPosition, cameraRotation, Vector3.one);
            Gizmos.DrawWireSphere(Vector3.zero, _cameraGizmoSize);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * _axisLength);

            if (_showCameraFrustum)
                Gizmos.DrawFrustum(
                    Vector3.zero,
                    _cameraPreset.FieldOfView,
                    5f,
                    0.1f,
                    16f / 9f);

            Gizmos.matrix = Matrix4x4.identity;
        }

        private static void DrawAxes(Vector3 position, Quaternion rotation, float length) //TODO
        {
            Gizmos.DrawLine(position, position + rotation * Vector3.right * length);
            Gizmos.DrawLine(position, position + rotation * Vector3.up * length);
            Gizmos.DrawLine(position, position + rotation * Vector3.forward * length);
        }

        private void DrawKnotLabel()
        {
#if UNITY_EDITOR
            Vector3 position = _combatCenter != null
                ? _combatCenter.position + Vector3.up * 1.5f
                : transform.position;

            string nextSpace = _nextMovementSpace != null
                ? _nextMovementSpace.name
                : "NONE";

            UnityEditor.Handles.Label(
                position,
                $"Combat Container : {_knotIndex}\nNext Space : {nextSpace}");
#endif
        }
    }
}