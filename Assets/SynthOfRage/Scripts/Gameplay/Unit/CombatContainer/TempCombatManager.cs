using System.Collections.Generic;
using _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Camera;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Splines;

namespace SynthOfRage.Scripts.Gameplay.Unit.CombatContainer
{
    /// <summary>
    /// Owns combat encounter selection and activation along the camera spline.
    /// VCameraSetup_Follow only receives presentation notifications.
    /// </summary>
    [DefaultExecutionOrder(110)]
    [DisallowMultipleComponent]
    public sealed class CombatManager : MonoBehaviour
    {
        [FormerlySerializedAs("combatContainers")]
        [Header("Combat Containers")]
        [SerializeField] private List<CombatContainer> _combatContainers = new();

        [FormerlySerializedAs("combatTolerance")]
        [Header("Knot Detection")]
        [SerializeField, Min(0f)] private float _combatTolerance = 0.01f;

        [FormerlySerializedAs("debugEnabled")]
        [Header("Debug")]
        [SerializeField] private bool _debugEnabled;

        private VCameraSetupFollow _cameraController;
        private CinemachineSplineDolly _autoScrollDolly;
        private SplineContainer _cameraSplineContainer;

        private readonly HashSet<int> _processedCombatKnotIndices = new();

        private CombatContainer _activeCombatContainer;
        private bool _initialized;

        public CombatContainer ActiveCombatContainer => _activeCombatContainer;
        public bool IsCombatActive => _activeCombatContainer != null;

        /// <summary>
        /// Supplies the camera rail references once VCameraSetup_Follow has
        /// validated and initialized its spline references.
        /// </summary>
        public void Initialize(
            VCameraSetupFollow controller,
            CinemachineSplineDolly dolly,
            SplineContainer splineContainer)
        {
            _cameraController = controller;
            _autoScrollDolly = dolly;
            _cameraSplineContainer = splineContainer;

            ValidateCombatContainers();
            _initialized = _cameraController != null &&
                          _autoScrollDolly != null &&
                          _cameraSplineContainer != null &&
                          _cameraSplineContainer.Spline != null;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_initialized)
                return;

            if (_activeCombatContainer != null)
            {
                CombatContainer.FightState state = _activeCombatContainer.State;

                if (state != CombatContainer.FightState.Starting &&
                    state != CombatContainer.FightState.Active &&
                    state != CombatContainer.FightState.Ending)
                {
                    // Also release the manager if an encounter was cancelled
                    // and therefore did not raise FightCompleted.
                    HandleCombatCompleted(_activeCombatContainer);
                }

                return;
            }

            CheckForReachedCombat();
        }

        private void CheckForReachedCombat()
        {
            if (_combatContainers == null ||
                _autoScrollDolly == null ||
                _cameraSplineContainer == null ||
                _cameraSplineContainer.Spline == null)
                return;

            float currentKnot = _autoScrollDolly.CameraPosition;
            CombatContainer reachedContainer = null;
            int reachedKnot = int.MaxValue;

            // Containers are selected by their KnotIndex, never by Inspector order.
            for (int i = 0; i < _combatContainers.Count; i++)
            {
                CombatContainer container = _combatContainers[i];

                if (container == null ||
                    _processedCombatKnotIndices.Contains(container.KnotIndex))
                    continue;

                int knotIndex = container.KnotIndex;

                if (knotIndex < 0 ||
                    knotIndex >= _cameraSplineContainer.Spline.Count)
                    continue;

                if (currentKnot < knotIndex - _combatTolerance)
                    continue;

                // If several knots were passed between frames, process the earliest first.
                if (knotIndex < reachedKnot)
                {
                    reachedKnot = knotIndex;
                    reachedContainer = container;
                }
            }

            if (reachedContainer != null)
                StartCombat(reachedContainer);
        }

        private void StartCombat(CombatContainer container)
        {
            if (!container || IsCombatActive)
                return;

            _activeCombatContainer = container;
            _processedCombatKnotIndices.Add(container.KnotIndex);
            container.FightCompleted += HandleCombatCompleted;

            // The camera controller applies presentation before the encounter starts.
            _cameraController.BeginCombatPresentation(container);
            container.ActivateFight();

            if (_debugEnabled)
            {
                Log.Info(
                    $"[{nameof(CombatManager)}] Combat lancé : {container.name} " +
                    $"(Knot {container.KnotIndex}).",
                    container
                );
            }
        }

        private void HandleCombatCompleted(CombatContainer container)
        {
            if (container != _activeCombatContainer)
                return;

            container.FightCompleted -= HandleCombatCompleted;
            _activeCombatContainer = null;

            _cameraController?.EndCombatPresentation(container);

            if (_debugEnabled)
            {
                Log.Info(
                    $"[{nameof(CombatManager)}] Combat terminé : {container.name}.",
                    container
                );
            }
        }

        private void ValidateCombatContainers()
        {
            if (_combatContainers == null || _cameraSplineContainer is not { Spline: not null })
                return;

            HashSet<int> usedKnotIndices = new();

            for (int i = 0; i < _combatContainers.Count; i++)
            {
                CombatContainer container = _combatContainers[i];

                if (container == null)
                    continue;

                if (container.KnotIndex < 0 ||
                    container.KnotIndex >= _cameraSplineContainer.Spline.Count)
                {
                    Log.Error(
                        $"[{nameof(CombatManager)}] Combat Container '{container.name}' : " +
                        $"Knot Index {container.KnotIndex} invalide.",
                        container
                    );

                    continue;
                }

                if (!usedKnotIndices.Add(container.KnotIndex))
                {
                    Log.Warn(
                        $"[{nameof(CombatManager)}] Plusieurs Combat Containers utilisent " +
                        $"le Knot Index {container.KnotIndex}. Un seul sera déclenché à ce knot.",
                        container
                    );
                }
            }
        }

        private void OnEnable()
        {
            if (_activeCombatContainer != null)
            {
                _activeCombatContainer.FightCompleted -= HandleCombatCompleted;
                _activeCombatContainer.FightCompleted += HandleCombatCompleted;
            }
        }

        private void OnDisable()
        {
            if (_activeCombatContainer != null)
                _activeCombatContainer.FightCompleted -= HandleCombatCompleted;
        }
    }
}
