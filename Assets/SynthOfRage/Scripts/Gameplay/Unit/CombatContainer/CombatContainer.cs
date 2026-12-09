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
            [SerializeField] private string displayName = "Wave";
            [SerializeField] private List<CombatSpawner> spawners = new();

            public string DisplayName => displayName;
            public IReadOnlyList<CombatSpawner> Spawners => spawners;
        }

        public enum FightState
        {
            Inactive,
            Starting,
            Active,
            Ending,
            Completed
        }

        [Header("Encounter Identity")]
        [SerializeField] private int knotIndex = -1;
        [SerializeField] private Transform combatCenter;

        [Header("Movement Spaces")]
        [Tooltip("MovementSpace that defines this combat arena.")]
        [SerializeField] private MovementSpace combatMovementSpace;
        [Tooltip("MovementSpace to use once this encounter has been completed.")]
        [SerializeField] private MovementSpace nextMovementSpace;

        [Header("Camera Presentation")]
        [FormerlySerializedAs("cameraPresetSo")]
        [SerializeField] private VCameraPresetSO cameraPreset;
        [FormerlySerializedAs("startShakePresetSo")]
        [SerializeField] private VCameraShakePresetSO startShakePreset;
        [SerializeField, Min(0f)] private float startShakeDelay;
        [FormerlySerializedAs("endShakePresetSo")]
        [SerializeField] private VCameraShakePresetSO endShakePreset;
        [SerializeField, Min(0f)] private float endShakeDelay;

        [Header("Waves")]
        [SerializeField] private List<CombatWave> waves = new();

        [Header("Combat Objects")]
        [Tooltip("Objects enabled when the fight starts.")]
        [SerializeField] private List<GameObject> objectsToEnable = new();
        [Tooltip("Objects disabled when the fight completes or is cancelled.")]
        [SerializeField] private List<GameObject> objectsToDisable = new();

        [Header("Combat Events")]
        [Tooltip("Optional local callbacks invoked alongside GameplayEvents.OnCombatStart.")]
        [SerializeField] private UnityEvent onFightStarted = new();
        [Tooltip("Optional local callbacks invoked alongside GameplayEvents.OnCombatEnd.")]
        [SerializeField] private UnityEvent onFightCompleted = new();

        [Header("Debug")]
        [SerializeField] private bool logStateChanges;

        [Header("Debug Gizmos")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField] private bool showCameraFrustum = true;
        [SerializeField, Min(0f)] private float centerGizmoSize = 0.5f;
        [SerializeField, Min(0f)] private float cameraGizmoSize = 0.35f;
        [SerializeField, Min(0f)] private float axisLength = 1.5f;

        private FightState state = FightState.Inactive;
        private int currentWaveIndex = -1;
        private float endPresentationTimer;
        private bool pendingCompletedResult;

        public int KnotIndex => knotIndex;
        public Transform CombatCenter => combatCenter;
        public MovementSpace CombatMovementSpace => combatMovementSpace;
        public MovementSpace NextMovementSpace => nextMovementSpace;
        public VCameraPresetSO CameraPreset => cameraPreset;
        public VCameraShakePresetSO StartShakePreset => startShakePreset;
        public VCameraShakePresetSO EndShakePreset => endShakePreset;
        public float StartShakeDelay => startShakeDelay;
        public float EndShakeDelay => endShakeDelay;
        public FightState State => state;
        public int CurrentWaveIndex => currentWaveIndex;
        public int WaveCount => waves != null ? waves.Count : 0;
        public bool IsFightActive => state == FightState.Starting || state == FightState.Active;

        public event Action<CombatContainer> FightStarted;
        public event Action<CombatContainer> FightCompleted;
        public event Action<CombatContainer, int> WaveStarted;
        public event Action<CombatContainer, int> WaveCompleted;

        private void FixedUpdate()
        {
            if (state == FightState.Ending)
            {
                TickEndPresentationDelay();
                return;
            }

            if (state != FightState.Active || waves == null || waves.Count == 0)
                return;

            if (currentWaveIndex < 0 || currentWaveIndex >= waves.Count)
                return;

            if (IsWaveCompleted(waves[currentWaveIndex]))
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
            if (state == FightState.Starting || state == FightState.Active)
                return;

            StopPresentationDelay();
            currentWaveIndex = -1;
            SetState(FightState.Starting);

            SetObjectsActive(objectsToEnable, true);

            OnCombatStart();
            onFightStarted?.Invoke();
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

            if (waves == null || waves.Count == 0)
                return;

            StartNextWave();
        }

        private void StartNextWave()
        {
            currentWaveIndex++;

            if (waves == null || currentWaveIndex >= waves.Count)
            {
                EndFight(completed: true);
                return;
            }

            CombatWave wave = waves[currentWaveIndex];
            if (wave?.Spawners != null)
            {
                for (int i = 0; i < wave.Spawners.Count; i++)
                {
                    CombatSpawner spawner = wave.Spawners[i];
                    if (spawner != null)
                        spawner.BeginWave();
                }
            }

            WaveStarted?.Invoke(this, currentWaveIndex);
            Log($"Wave {currentWaveIndex + 1}/{waves.Count} started.");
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
            CombatWave completedWave = waves[currentWaveIndex];

            for (int i = 0; i < completedWave.Spawners.Count; i++)
                completedWave.Spawners[i]?.StopWave();

            WaveCompleted?.Invoke(this, currentWaveIndex);
            Log($"Wave {currentWaveIndex + 1}/{waves.Count} completed.");

            StartNextWave();
        }

        private void EndFight(bool completed)
        {
            if (state == FightState.Inactive || state == FightState.Completed ||
                state == FightState.Ending)
                return;

            StopPresentationDelay();
            SetState(FightState.Ending);

            StopAllSpawners();
            OnCombatEnd();

            pendingCompletedResult = completed;
            endPresentationTimer = Mathf.Max(0f, endShakeDelay);

            if (endPresentationTimer <= 0f)
                FinishFight(pendingCompletedResult);
        }

        private void TickEndPresentationDelay()
        {
            if (endPresentationTimer > 0f)
            {
                endPresentationTimer -= Time.fixedDeltaTime;
                if (endPresentationTimer > 0f)
                    return;
            }

            FinishFight(pendingCompletedResult);
        }

        private void FinishFight(bool completed)
        {
            endPresentationTimer = 0f;
            SetObjectsActive(objectsToDisable, false);
            onFightCompleted?.Invoke();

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
            if (waves == null)
                return;

            for (int w = 0; w < waves.Count; w++)
            {
                CombatWave wave = waves[w];
                if (wave?.Spawners == null)
                    continue;

                for (int s = 0; s < wave.Spawners.Count; s++)
                    wave.Spawners[s]?.StopWave();
            }
        }

        private void StopPresentationDelay()
        {
            endPresentationTimer = 0f;
            pendingCompletedResult = false;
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
            state = newState;
            Log($"State: {newState}");
        }

        private void Log(string message)
        {
            if (logStateChanges)
                Debug.Log.Info($"[CombatContainer:{name}] {message}");
        }

        private void OnDisable()
        {
            StopPresentationDelay();
            StopAllSpawners();
        }

        private void OnDrawGizmos() //TODO
        {
            if (!showGizmos)
                return;

            DrawCombatCenter();
            DrawCombatMovementSpace();
            DrawNextMovementSpace();
            DrawPresetCamera();
            DrawKnotLabel();
        }

        private void DrawCombatCenter() //TODO
        {
            if (combatCenter == null)
                return;

            Gizmos.matrix = combatCenter.localToWorldMatrix;
            Gizmos.DrawWireSphere(Vector3.zero, centerGizmoSize);
            DrawAxes(Vector3.zero, Quaternion.identity, axisLength);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void DrawCombatMovementSpace() //TODO
        {
            if (combatMovementSpace == null)
                return;

            Transform movementSpaceTransform = combatMovementSpace.transform;

            Gizmos.matrix = movementSpaceTransform.localToWorldMatrix;
            DrawAxes(Vector3.zero, Quaternion.identity, axisLength);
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
            if (nextMovementSpace == null)
                return;

            Vector3 start = combatCenter != null ? combatCenter.position : transform.position;
            Vector3 end = nextMovementSpace.transform.position;

            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.2f);
        }

        private void DrawPresetCamera() //TODO
        {
            if (combatCenter == null || cameraPreset == null)
                return;

            Vector3 cameraPosition = combatCenter.TransformPoint(cameraPreset.CameraOffset);
            Quaternion cameraRotation = combatCenter.rotation *
                                        Quaternion.Euler(cameraPreset.CameraRotation);

            Gizmos.DrawLine(combatCenter.position, cameraPosition);

            Gizmos.matrix = Matrix4x4.TRS(cameraPosition, cameraRotation, Vector3.one);
            Gizmos.DrawWireSphere(Vector3.zero, cameraGizmoSize);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * axisLength);

            if (showCameraFrustum)
                Gizmos.DrawFrustum(
                    Vector3.zero,
                    cameraPreset.FieldOfView,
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
            Vector3 position = combatCenter != null
                ? combatCenter.position + Vector3.up * 1.5f
                : transform.position;

            string nextSpace = nextMovementSpace != null
                ? nextMovementSpace.name
                : "NONE";

            UnityEditor.Handles.Label(
                position,
                $"Combat Container : {knotIndex}\nNext Space : {nextSpace}");
#endif
        }
    }
}