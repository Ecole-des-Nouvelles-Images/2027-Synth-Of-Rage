using System.Collections.Generic;
using _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem;
using SynthOfRage.Scripts.Debug;
using Unity.Cinemachine;
using UnityEngine;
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
        [Header("Combat Containers")]
        [SerializeField] private List<CombatContainer> combatContainers = new();

        [Header("Knot Detection")]
        [SerializeField, Min(0f)] private float combatTolerance = 0.01f;

        [Header("Debug")]
        [SerializeField] private bool debugEnabled;

        private VCameraSetup_Follow cameraController;
        private CinemachineSplineDolly autoScrollDolly;
        private SplineContainer cameraSplineContainer;

        private readonly HashSet<int> processedCombatKnotIndices = new();

        private CombatContainer activeCombatContainer;
        private bool initialized;

        public CombatContainer ActiveCombatContainer => activeCombatContainer;
        public bool IsCombatActive => activeCombatContainer != null;

        /// <summary>
        /// Supplies the camera rail references once VCameraSetup_Follow has
        /// validated and initialized its spline references.
        /// </summary>
        public void Initialize(
            VCameraSetup_Follow controller,
            CinemachineSplineDolly dolly,
            SplineContainer splineContainer)
        {
            cameraController = controller;
            autoScrollDolly = dolly;
            cameraSplineContainer = splineContainer;

            ValidateCombatContainers();
            initialized = cameraController != null &&
                          autoScrollDolly != null &&
                          cameraSplineContainer != null &&
                          cameraSplineContainer.Spline != null;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !initialized)
                return;

            if (activeCombatContainer != null)
            {
                CombatContainer.FightState state = activeCombatContainer.State;

                if (state != CombatContainer.FightState.Starting &&
                    state != CombatContainer.FightState.Active &&
                    state != CombatContainer.FightState.Ending)
                {
                    // Also release the manager if an encounter was cancelled
                    // and therefore did not raise FightCompleted.
                    HandleCombatCompleted(activeCombatContainer);
                }

                return;
            }

            CheckForReachedCombat();
        }

        private void CheckForReachedCombat()
        {
            if (combatContainers == null ||
                autoScrollDolly == null ||
                cameraSplineContainer == null ||
                cameraSplineContainer.Spline == null)
                return;

            float currentKnot = autoScrollDolly.CameraPosition;
            CombatContainer reachedContainer = null;
            int reachedKnot = int.MaxValue;

            // Containers are selected by their KnotIndex, never by Inspector order.
            for (int i = 0; i < combatContainers.Count; i++)
            {
                CombatContainer container = combatContainers[i];

                if (container == null ||
                    processedCombatKnotIndices.Contains(container.KnotIndex))
                    continue;

                int knotIndex = container.KnotIndex;

                if (knotIndex < 0 ||
                    knotIndex >= cameraSplineContainer.Spline.Count)
                    continue;

                if (currentKnot < knotIndex - combatTolerance)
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
            if (container == null || IsCombatActive)
                return;

            activeCombatContainer = container;
            processedCombatKnotIndices.Add(container.KnotIndex);
            container.FightCompleted += HandleCombatCompleted;

            // The camera controller applies presentation before the encounter starts.
            cameraController.BeginCombatPresentation(container);
            container.ActivateFight(true);

            if (debugEnabled)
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
            if (container != activeCombatContainer)
                return;

            container.FightCompleted -= HandleCombatCompleted;
            activeCombatContainer = null;

            cameraController?.EndCombatPresentation(container);

            if (debugEnabled)
            {
                Log.Info(
                    $"[{nameof(CombatManager)}] Combat terminé : {container.name}.",
                    container
                );
            }
        }

        private void ValidateCombatContainers()
        {
            if (combatContainers == null ||
                cameraSplineContainer == null ||
                cameraSplineContainer.Spline == null)
                return;

            HashSet<int> usedKnotIndices = new();

            for (int i = 0; i < combatContainers.Count; i++)
            {
                CombatContainer container = combatContainers[i];

                if (container == null)
                    continue;

                if (container.KnotIndex < 0 ||
                    container.KnotIndex >= cameraSplineContainer.Spline.Count)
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
            if (activeCombatContainer != null)
            {
                activeCombatContainer.FightCompleted -= HandleCombatCompleted;
                activeCombatContainer.FightCompleted += HandleCombatCompleted;
            }
        }

        private void OnDisable()
        {
            if (activeCombatContainer != null)
                activeCombatContainer.FightCompleted -= HandleCombatCompleted;
        }
    }
}
