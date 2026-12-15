using System.Collections;

using _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem.CameraShakes;
using _Old.BPM_System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.SO.Camera;
using SynthOfRage.Scripts.Gameplay.Unit.CombatContainer;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Gameplay.Unit.Movement.Transitions;

using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Splines;

using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;
using UnityDebug = UnityEngine.Debug;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem
{
    [DefaultExecutionOrder(100)]
    public class VCameraSetupFollow : MonoBehaviour
    {
        [FormerlySerializedAs("autoScrollCamera")]
        [Header("Cameras")]
        [SerializeField] private CinemachineCamera _autoScrollCamera;
        [FormerlySerializedAs("autoScrollRotationRoot")]
        [Tooltip("Parent dédié à la rotation principale de CM_AutoScroll. Le Pan Tilt reste sur la caméra enfant et utilise Parent Object comme Reference Frame.")]
        [SerializeField] private Transform _autoScrollRotationRoot;
        [FormerlySerializedAs("combatCamera")] [SerializeField] private CinemachineCamera _combatCamera;

        [FormerlySerializedAs("autoScrollDolly")]
        [Header("Camera Rail - CS")]
        [Tooltip("Spline physique suivie par la caméra.")]
        [SerializeField] private CinemachineSplineDolly _autoScrollDolly;

        [FormerlySerializedAs("gameplaySplineContainer")]
        [Header("Gameplay Rail - GS")]
        [Tooltip("Spline représentant le véritable parcours de gameplay des joueurs.")]
        [SerializeField] private SplineContainer _gameplaySplineContainer;

        [FormerlySerializedAs("gameplayProjectionSamples")]
        [Tooltip("Nombre d'échantillons précalculés pour la projection des joueurs.")]
        [SerializeField, Range(50, 2000)] private int _gameplayProjectionSamples = 750;

        [FormerlySerializedAs("gameplayProjectionSearchWindow")]
        [Tooltip("Fenêtre de recherche autour de la progression précédente, en Knots.")]
        [SerializeField, Min(0.1f)] private float _gameplayProjectionSearchWindow = 3f;

        [FormerlySerializedAs("blendProjectionSearchWindow")]
        [Tooltip("Fenêtre de recherche pour les extrémités des transitions MovementSpace.")]
        [SerializeField, Min(0.1f)] private float _blendProjectionSearchWindow = 12f;

        [FormerlySerializedAs("gameplayProjectionWarningDistance")]
        [Tooltip("Distance maximale entre le joueur et la GameplaySpline avant avertissement.")]
        [SerializeField, Min(0f)] private float _gameplayProjectionWarningDistance = 5f;

        [FormerlySerializedAs("projectionContinuityWeight")]
        [Tooltip("Poids de continuité de projection.")]
        [SerializeField, Min(0f)] private float _projectionContinuityWeight = 0.2f;

        [FormerlySerializedAs("debugGameplaySpline")] [SerializeField] private bool _debugGameplaySpline;

        [FormerlySerializedAs("avatars")]
        [Header("Avatars")]
        [Tooltip("Optional explicit Avatar order. Scene Avatars are also discovered automatically.")]
        [SerializeField] private List<Avatar> _avatars = new();

        [FormerlySerializedAs("avatarRefreshInterval")]
        [Tooltip("Interval used to discover Avatars spawned at runtime.")]
        [SerializeField, Min(0.05f)] private float _avatarRefreshInterval = 0.5f;

        [FormerlySerializedAs("initialMovementSpace")]
        [Header("Initial Movement Space")]
        [SerializeField] private MovementSpace _initialMovementSpace;

        [FormerlySerializedAs("playerLeashEnabled")]
        [Header("Player Group Leash")]
        [Tooltip("Active la limitation de distance des joueurs par rapport au centre moyen du groupe.")]
        [SerializeField] private bool _playerLeashEnabled = true;

        [FormerlySerializedAs("maximumPlayerSpacing")]
        [Tooltip("Rayon maximal autorisé autour du centre moyen de tous les joueurs actifs.")]
        [SerializeField, Min(0.1f)] private float _maximumPlayerSpacing = 10f;

        [FormerlySerializedAs("playerLeashSmoothTime")]
        [Tooltip("Temps de lissage de la correction du leash. 0 applique la correction immédiatement.")]
        [SerializeField, Min(0f)] private float _playerLeashSmoothTime = 0.08f;

        [FormerlySerializedAs("playerLeashMaxCorrectionSpeed")]
        [Tooltip("Vitesse maximale de correction du leash. 0 signifie illimitée.")]
        [SerializeField, Min(0f)] private float _playerLeashMaxCorrectionSpeed = 30f;

        [FormerlySerializedAs("debugPlayerLeash")] [SerializeField] private bool _debugPlayerLeash;

        [FormerlySerializedAs("protectCameraDuringPlayer1Respawn")]
        [Header("Player 1 Respawn Protection")]
        [SerializeField] private bool _protectCameraDuringPlayer1Respawn = true;
        [FormerlySerializedAs("player1FallDetectionHeight")] [SerializeField] private float _player1FallDetectionHeight = -10f;
        [FormerlySerializedAs("player1RespawnRecoveryDelay")] [SerializeField, Min(0f)] private float _player1RespawnRecoveryDelay = 0.5f;
        [FormerlySerializedAs("player1RespawnDetectionDistance")] [SerializeField, Min(0f)] private float _player1RespawnDetectionDistance = 5f;
        [FormerlySerializedAs("player1RespawnRecoverySmoothTime")] [SerializeField, Min(0f)] private float _player1RespawnRecoverySmoothTime = 1f;
        [FormerlySerializedAs("debugPlayer1Respawn")] [SerializeField] private bool _debugPlayer1Respawn;

        [FormerlySerializedAs("constrainAllPlayersToCamera")]
        [Header("Multiplayer Camera Constraint")]
        [Tooltip("Maintient tous les joueurs dans les limites relatives à la caméra.")]
        [SerializeField] private bool _constrainAllPlayersToCamera = true;

        [FormerlySerializedAs("cameraBoundaryOffsetLeft")]
        [Header("Camera Boundary Offsets")]
        [Tooltip("Décalage du mur gauche. Positif = autorise le joueur à sortir de l'écran.")]
        [SerializeField, Range(-1f, 2f)]
        private float _cameraBoundaryOffsetLeft = 0.10f;

        [FormerlySerializedAs("cameraBoundaryOffsetRight")]
        [Tooltip("Décalage du mur droit. Positif = autorise le joueur à sortir de l'écran.")]
        [SerializeField, Range(-1f, 2f)]
        private float _cameraBoundaryOffsetRight = 0.10f;

        [FormerlySerializedAs("cameraBoundaryOffsetBottom")]
        [Tooltip("Décalage du mur inférieur. Positif = autorise le joueur à sortir de l'écran.")]
        [SerializeField, Range(-1f, 2f)]
        private float _cameraBoundaryOffsetBottom = 0.10f;

        [FormerlySerializedAs("cameraBoundaryOffsetTop")]
        [Tooltip("Décalage du mur supérieur. Positif = autorise le joueur à sortir de l'écran.")]
        [SerializeField, Range(-1f, 2f)]
        private float _cameraBoundaryOffsetTop = 0.10f;

        [FormerlySerializedAs("cameraConstraintSmoothTime")]
        [Tooltip("Temps de lissage de la correction. 0 applique la correction immédiatement.")]
        [SerializeField, Min(0f)]
        private float _cameraConstraintSmoothTime = 0.05f;

        [FormerlySerializedAs("cameraConstraintMaxCorrectionSpeed")]
        [Tooltip("Vitesse maximale de correction. 0 signifie illimitée.")]
        [SerializeField, Min(0f)]
        private float _cameraConstraintMaxCorrectionSpeed = 40f;

        [FormerlySerializedAs("debugCameraConstraint")] [SerializeField] private bool _debugCameraConstraint = true;

        [FormerlySerializedAs("drawCameraConstraintGizmos")]
        [Header("Camera Constraint Gizmos")]
        [SerializeField] private bool _drawCameraConstraintGizmos = true;
        [FormerlySerializedAs("drawCameraConstraintGizmosAlways")] [SerializeField] private bool _drawCameraConstraintGizmosAlways = true;
        [FormerlySerializedAs("debugBoundsReferenceDepth")] [SerializeField, Min(0.1f)] private float _debugBoundsReferenceDepth = 10f;
        [FormerlySerializedAs("debugBoundsVisualScale")] [SerializeField, Min(0.01f)] private float _debugBoundsVisualScale = 1f;
        [FormerlySerializedAs("drawBoundsAtEachPlayerDepth")] [SerializeField] private bool _drawBoundsAtEachPlayerDepth = true;
        [FormerlySerializedAs("drawDebugBoundsMarkers")] [SerializeField] private bool _drawDebugBoundsMarkers = true;
#if UNITY_EDITOR
        [FormerlySerializedAs("drawDebugBoundsLabels")] [SerializeField] private bool _drawDebugBoundsLabels = true;
#endif

        [FormerlySerializedAs("followSmoothTime")]
        [Header("Position Follow")]
        [SerializeField, Min(0f)] private float _followSmoothTime = 0.5f;
        [FormerlySerializedAs("blendFollowSmoothTime")] [SerializeField, Min(0f)] private float _blendFollowSmoothTime = 0.12f;
        [FormerlySerializedAs("blendTargetMaxSpeed")] [SerializeField, Min(0f)] private float _blendTargetMaxSpeed = 3f;

        [FormerlySerializedAs("framingCorrectionEnabled")]
        [Header("Camera Framing")]
        [SerializeField] private bool _framingCorrectionEnabled = true;
        [FormerlySerializedAs("framingTargetOffset")] [SerializeField] private Vector3 _framingTargetOffset = new(0f, 1f, 0f);
        [FormerlySerializedAs("desiredViewportX")] [SerializeField, Range(0.1f, 0.9f)] private float _desiredViewportX = 0.5f;
        [FormerlySerializedAs("horizontalDeadZoneHalfWidth")] [SerializeField, Range(0.02f, 0.45f)] private float _horizontalDeadZoneHalfWidth = 0.18f;
        [FormerlySerializedAs("maxHorizontalCorrectionAngle")] [SerializeField, Range(0f, 20f)] private float _maxHorizontalCorrectionAngle = 4f;
        [FormerlySerializedAs("horizontalCorrectionSmoothTime")] [SerializeField, Min(0f)] private float _horizontalCorrectionSmoothTime = 0.18f;
        [FormerlySerializedAs("framingMultiplierDuringBlend")] [SerializeField, Range(0f, 1f)] private float _framingMultiplierDuringBlend;

        [FormerlySerializedAs("outputCamera")] [SerializeField] private Camera _outputCamera;

        [FormerlySerializedAs("groupFramingEnabled")]
        [Header("Group Camera Framing")]
        [Tooltip("Active le FOV dynamique uniquement lorsque plusieurs joueurs sont actifs.")]
        [SerializeField] private bool _groupFramingEnabled = true;

        [FormerlySerializedAs("groupFramingMargin")]
        [Tooltip("Marge supplémentaire appliquée au calcul du FOV nécessaire.")]
        [SerializeField, Min(1f)] private float _groupFramingMargin = 1.2f;

        [FormerlySerializedAs("minGroupFieldOfView")]
        [Tooltip("FOV minimal en multijoueur. Il correspond au cadrage le plus rapproché.")]
        [SerializeField, Range(30f, 100f)] private float _minGroupFieldOfView = 45f;

        [FormerlySerializedAs("maxGroupFieldOfView")]
        [Tooltip("FOV maximal en multijoueur. Il définit la limite de recul de la caméra.")]
        [SerializeField, Range(30f, 120f)] private float _maxGroupFieldOfView = 75f;

        [FormerlySerializedAs("groupFovSmoothTime")]
        [Tooltip("Temps de transition entre les valeurs de FOV.")]
        [SerializeField, Min(0f)] private float _groupFovSmoothTime = 0.25f;

        [FormerlySerializedAs("combatManager")]
        [Header("Combat")]
        [SerializeField] private CombatManager _combatManager;

        [FormerlySerializedAs("useCombatStem")]
        [Header("Audio - Combat Stem")]
        [SerializeField] private bool _useCombatStem = true;
        [FormerlySerializedAs("combatStemId")] [SerializeField] private string _combatStemId = "Drums_C";

        [FormerlySerializedAs("debugEnabled")]
        [Header("Debug")]
        [SerializeField] private bool _debugEnabled;

        // =========================================================
        // SPLINES
        // =========================================================

        private SplineContainer _cameraSplineContainer;

        private float _currentSplinePosition;
        private float _targetSplinePosition;
        private float _splineVelocity;

        private float _currentGameplaySplinePosition;
        private Avatar _focusedTrackingPlayer;
        private bool _gameplayProjectionInitialized;
        private bool _splineCorrespondenceValid;

        // =========================================================
        // INDIVIDUAL PLAYER PROJECTION
        // =========================================================

        private sealed class PlayerProjectionState
        {
            public float Knot;
            public int SampleIndex = -1;
            public Vector3 LastWorldPosition; // TODO: Unused
            public bool Initialized;
        }

        private readonly Dictionary<Avatar, PlayerProjectionState>
            _playerProjectionStates = new();

        private readonly List<Avatar> _playersToRemove = new();

        private Vector3[] _gameplayProjectionWorldSamples;
        private float[] _gameplayProjectionKnotSamples;

        private int _gameplayProjectionSampleCount;
        private float _gameplayProjectionAverageSampleSpacing;

        private Spline _cachedGameplaySpline;
        private int _cachedGameplayKnotCount;
        private Matrix4x4 _cachedGameplayLocalToWorldMatrix;

        // =========================================================
        // FOLLOW / BLEND
        // =========================================================

        private bool _previousFrameWasBlend;
        private bool _currentBlendActive;

        private bool _blendRailCacheValid;
        private MovementSpace _cachedBlendSource;
        private MovementSpace _cachedBlendTarget;
        private MovementSpace.Boundary _cachedBlendSourceBoundary;
        private MovementSpace.Boundary _cachedBlendTargetBoundary;
        private Vector3 _cachedBlendWorldEnd;
        private float _cachedBlendStartSplinePosition;
        private float _cachedBlendEndSplinePosition;

        // =========================================================
        // CAMERA ROTATION
        // =========================================================

        private Quaternion _cameraRotationOffsetFromMovementSpace = Quaternion.identity;
        private float _currentHorizontalCorrection;
        private float _horizontalCorrectionVelocity;
        private bool _cameraReferenceInitialized;

        // =========================================================
        // GROUP FOV
        // =========================================================

        private float _baseAutoScrollFov;
        private float _currentGroupFov;
        private float _groupFovVelocity;

        // =========================================================
        // COMBAT
        // =========================================================

        private bool _combatMode;
        private int _debugUpdateCounter;
        private CombatContainer _currentCombatContainer;

        private Coroutine _pendingCombatShake;
        private MovementSpace _movementSpaceBeforeCombat;
        private float _nextAvatarRefreshTime;

        // =========================================================
        // PLAYER COLLECTIONS
        // =========================================================

        private readonly List<Avatar> _cachedAvatars = new();

        // Réutilisation des positions pour les calculs de groupe.
        // Évite de créer un tableau à chaque FixedUpdate.
        private readonly List<Vector3> _cachedLeashPositions = new();

        private Vector3 _cachedGroupCenter;

        // =========================================================
        // LEASH / CAMERA CONSTRAINT STATE
        // =========================================================

        private readonly Dictionary<Avatar, Vector3> _leashVelocities = new();
        private readonly Dictionary<Avatar, Vector3> _cameraConstraintVelocities = new();

        // =========================================================
        // PLAYER 1 RESPAWN STATE
        // =========================================================

        private bool _player1CameraFrozen;
        private bool _player1RespawnPositionDetected;
        private float _player1RespawnRecoveryTimer;

        private Vector3 _player1LastValidPosition;
        private Vector3 _player1FallPosition;

        private Avatar _trackedPlayer1;

        private float _frozenSplinePosition;

        private bool _respawnRecoveryActive;
        private float _respawnRecoveryVelocity;

        // =========================================================
        // INITIALIZATION
        // =========================================================

        private void Start()
        {
            if (!ValidateReferences())
                return;

            _cameraSplineContainer = _autoScrollDolly.Spline;

            if (_cameraSplineContainer == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] Aucun CameraSpline Container assigné.",
                    this
                );
                return;
            }

            if (_gameplaySplineContainer == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] GameplaySpline non assignée.",
                    this
                );
                return;
            }

            _autoScrollDolly.PositionUnits = PathIndexUnit.Knot;

            _outputCamera ??= Camera.main;

            _baseAutoScrollFov = _autoScrollCamera.Lens.FieldOfView;

            _minGroupFieldOfView = Mathf.Clamp(_minGroupFieldOfView, 30f, 100f);
            _maxGroupFieldOfView = Mathf.Clamp(
                _maxGroupFieldOfView,
                _minGroupFieldOfView,
                120f
            );

            _currentGroupFov = Mathf.Clamp(
                _baseAutoScrollFov,
                _minGroupFieldOfView,
                _maxGroupFieldOfView
            );

            _currentSplinePosition = _autoScrollDolly.CameraPosition;
            _targetSplinePosition = _currentSplinePosition;

            _autoScrollCamera.gameObject.SetActive(true);
            _combatCamera.gameObject.SetActive(true);

            BuildGameplayProjectionCache();
            ValidateSplineCorrespondence();

            if (!_splineCorrespondenceValid)
                return;

            ApplyCameraState();
            ApplyInitialMovementSpace();

            InitializeCameraReference();
            ApplyMovementSpaceCameraRotationImmediate();

            if (_combatManager != null)
                _combatManager.Initialize(this, _autoScrollDolly, _cameraSplineContainer);
            else
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] Aucun CombatManager assigné.",
                    this
                );

            InitializePlayer1RespawnTracking();
        }

        private void OnEnable()
        {
            _nextAvatarRefreshTime = 0f;
        }

        private void OnDisable()
        {
            SetCombatStem(false);

            _currentCombatContainer = null;
        }

        // =========================================================
        // FIXED UPDATE - PHYSICS AND PLAYER CONSTRAINTS
        // =========================================================

        private void FixedUpdate()
        {
            if (!Application.isPlaying || _combatMode)
                return;



            CollectAllPlayers();

            if (_cachedAvatars.Count <= 1)
            {
                _leashVelocities.Clear();
                _cameraConstraintVelocities.Clear();
                _cachedLeashPositions.Clear();
                return;
            }

            // La leash collective est appliquée en premier.
            // Elle utilise le centre moyen du groupe, et non Player 1.
            ApplyPlayerSpacingLeash();

            // Les murs caméra restent une contrainte indépendante.
            // Ils s'appliquent à tous les joueurs, y compris Player 1.
            if (_constrainAllPlayersToCamera)
                ConstrainAllPlayersToCamera();
        }

        // =========================================================
        // GROUP CENTER
        // =========================================================

        /// <summary>
        /// Calcule le centre géométrique moyen de tous les joueurs actifs.
        /// Aucun joueur n'est utilisé comme ancre.
        /// </summary>


        /// <summary>
        /// Applique le lissage commun aux corrections physiques des joueurs.
        /// Chaque système conserve son propre cache de vélocité.
        /// </summary>
        private static Vector3 SmoothCorrection(
            Avatar movement,
            Vector3 correction,
            Dictionary<Avatar, Vector3> velocities,
            float smoothTime,
            float maxCorrectionSpeed,
            float deltaTime)
        {
            if (smoothTime <= 0f)
            {
                velocities.Remove(movement);
                return correction;
            }

            Vector3 velocity = velocities.TryGetValue(
                movement,
                out Vector3 existingVelocity
            )
                ? existingVelocity
                : Vector3.zero;

            correction = Vector3.SmoothDamp(
                Vector3.zero,
                correction,
                ref velocity,
                smoothTime,
                maxCorrectionSpeed > 0f
                    ? maxCorrectionSpeed
                    : Mathf.Infinity,
                deltaTime
            );

            velocities[movement] = velocity;
            return correction;
        }

        private static void ApplyAvatarMovement(Avatar avatar, Vector3 worldDisplacement)
        {
            if (avatar == null || worldDisplacement.sqrMagnitude <= 0.000001f)
                return;

            CharacterController controller = avatar.GetComponent<CharacterController>();

            if (controller != null &&
                controller.enabled &&
                avatar.gameObject.activeInHierarchy)
            {
                controller.Move(worldDisplacement);
            }
        }

        // =========================================================
        // COLLECTIVE PLAYER LEASH
        // =========================================================

        /// <summary>
        /// Maintient chaque joueur dans un rayon maximal autour du centre
        /// moyen de tous les joueurs actifs.
        ///
        /// Contrairement à l'ancienne version, aucun joueur n'est une ancre.
        /// Les corrections sont calculées à partir d'un même instantané
        /// des positions afin d'éviter les dépendances à l'ordre de la liste.
        /// </summary>
        private void ApplyPlayerSpacingLeash()
        {
            if (!_playerLeashEnabled ||
                _maximumPlayerSpacing <= 0f ||
                _cachedAvatars.Count <= 1)
            {
                _leashVelocities.Clear();
                return;
            }

            // -----------------------------------------------------
            // 1. Snapshot des positions et calcul du centre moyen.
            // -----------------------------------------------------

            _cachedLeashPositions.Clear();

            Vector3 groupCenter = Vector3.zero;
            int validPlayerCount = 0;

            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                Avatar movement = _cachedAvatars[i];

                if (!movement)
                {
                    _cachedLeashPositions.Add(Vector3.zero);
                    continue;
                }

                Vector3 position = movement.transform.position;

                _cachedLeashPositions.Add(position);

                groupCenter += position;
                validPlayerCount++;
            }

            if (validPlayerCount <= 1)
            {
                _leashVelocities.Clear();
                return;
            }

            groupCenter /= validPlayerCount;

            _cachedGroupCenter = groupCenter;

            float maxDistanceSquared =
                _maximumPlayerSpacing * _maximumPlayerSpacing;

            float fixedDeltaTime = Time.fixedDeltaTime;

            // -----------------------------------------------------
            // 2. Correction individuelle autour du centre commun.
            // -----------------------------------------------------

            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                Avatar movement = _cachedAvatars[i];

                if (!movement)
                    continue;

                Vector3 playerPosition = _cachedLeashPositions[i];

                Vector3 offset = playerPosition - groupCenter;
                float distanceSquared = offset.sqrMagnitude;

                if (distanceSquared <= maxDistanceSquared ||
                    distanceSquared <= 0.0001f)
                {
                    _leashVelocities.Remove(movement);
                    continue;
                }

                float distance = Mathf.Sqrt(distanceSquared);

                // Position maximale autorisée autour du centre moyen.
                Vector3 targetPosition =
                    groupCenter +
                    offset * (_maximumPlayerSpacing / distance);

                Vector3 correction =
                    targetPosition - playerPosition;

                correction = SmoothCorrection(
                    movement,
                    correction,
                    _leashVelocities,
                    _playerLeashSmoothTime,
                    _playerLeashMaxCorrectionSpeed,
                    fixedDeltaTime
                );

                if (correction.sqrMagnitude <= 0.000001f)
                    continue;

                ApplyAvatarMovement(movement, correction);

                if (_debugPlayerLeash && _debugEnabled)
                {
                    UnityDebug.Log(
                        $"[{nameof(VCameraSetupFollow)}] COLLECTIVE LEASH | " +
                        $"Player={movement.name} | " +
                        $"GroupCenter={groupCenter} | " +
                        $"Distance={distance:F2} | " +
                        $"MaximumRadius={_maximumPlayerSpacing:F2} | " +
                        $"Correction={correction}",
                        movement
                    );
                }
            }
        }

        // =========================================================
        // UPDATE
        // =========================================================

        private void Update()
        {
            if (_debugEnabled && ++_debugUpdateCounter >= 30)
            {
                _debugUpdateCounter = 0;

                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"CS={_currentSplinePosition:F3} | " +
                    $"GS={_currentGameplaySplinePosition:F3} | " +
                    $"Target={_targetSplinePosition:F3} | " +
                    $"Blend={_currentBlendActive} | " +
                    $"Players={_cachedAvatars.Count} | " +
                    $"GroupCenter={_cachedGroupCenter} | " +
                    $"RespawnFrozen={_player1CameraFrozen} | " +
                    $"ProjectionStates={_playerProjectionStates.Count}",
                    this
                );
            }

            if (!_splineCorrespondenceValid)
                return;

            if (_combatMode)
            {
                if (!_currentCombatContainer || _currentCombatContainer.State is not CombatContainer.FightState.Active and not CombatContainer.FightState.Starting and not CombatContainer.FightState.Ending)
                {
                    EndCombat();
                }

                return;
            }

            UpdatePlayer1RespawnProtection();
        }

        // =========================================================
        // LATE UPDATE - CAMERA
        // =========================================================

        private void LateUpdate()
        {
            if (_combatMode || !_splineCorrespondenceValid)
                return;

            UpdateFollow();
            UpdateAutoScrollCameraRotation();
            UpdateGroupFraming();
        }

        // =========================================================
        // PLAYER COLLECTION
        // =========================================================

        private void CollectAllPlayers()
        {
            if (Time.unscaledTime >= _nextAvatarRefreshTime)
                RefreshAvatars();

            for (int i = _cachedAvatars.Count - 1; i >= 0; i--)
            {
                Avatar avatar = _cachedAvatars[i];
                if (!avatar || !avatar.isActiveAndEnabled || !avatar.gameObject.activeInHierarchy)
                {
                    _cachedAvatars.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Refreshes the active Avatar cache. Explicitly assigned Avatars keep
        /// their Inspector order; any other active scene Avatars are appended.
        /// Call this after a custom spawn workflow when immediate registration is required.
        /// </summary>
        public void RefreshAvatars()
        {
            _cachedAvatars.Clear();

            if (_avatars != null)
            {
                for (int i = 0; i < _avatars.Count; i++)
                {
                    Avatar avatar = _avatars[i];

                    if (avatar && avatar is { isActiveAndEnabled: true, gameObject: { activeInHierarchy: true } } && !_cachedAvatars.Contains(avatar))
                    {
                        _cachedAvatars.Add(avatar);
                    }
                }
            }

            Avatar[] sceneAvatars = FindObjectsByType<Avatar>();

            for (int i = 0; i < sceneAvatars.Length; i++)
            {
                Avatar avatar = sceneAvatars[i];

                if (avatar && !_cachedAvatars.Contains(avatar))
                    _cachedAvatars.Add(avatar);
            }

            _nextAvatarRefreshTime =
                Time.unscaledTime + Mathf.Max(0.05f, _avatarRefreshInterval);
        }

        private Avatar GetPlayer1()
        {
            CollectAllPlayers();

            return _cachedAvatars.Count > 0
                ? _cachedAvatars[0]
                : null;
        }

        private bool HasValidAvatar()
        {
            CollectAllPlayers();

            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                if (_cachedAvatars[i])
                    return true;
            }

            return false;
        }

        // =========================================================
        // PLAYER 1 RESPAWN PROTECTION
        // =========================================================

        private void InitializePlayer1RespawnTracking()
        {
            if (!_protectCameraDuringPlayer1Respawn)
                return;

            _trackedPlayer1 = GetPlayer1();

            if (_trackedPlayer1 != null)
                _player1LastValidPosition = _trackedPlayer1.transform.position;
        }

        private void UpdatePlayer1RespawnProtection()
        {
            if (!_protectCameraDuringPlayer1Respawn)
                return;

            Avatar player1 = GetPlayer1();

            if (!player1)
                return;

            if (_trackedPlayer1 != player1)
            {
                _trackedPlayer1 = player1;

                if (!_player1CameraFrozen)
                    _player1LastValidPosition = player1.transform.position;

                ResetGameplayProjection();
                return;
            }

            Vector3 playerPosition = player1.transform.position;

            if (!_player1CameraFrozen &&
                playerPosition.y <= _player1FallDetectionHeight)
            {
                FreezePlayer1Camera(playerPosition);
                return;
            }

            if (!_player1CameraFrozen)
            {
                _player1LastValidPosition = playerPosition;
                return;
            }

            if (!_player1RespawnPositionDetected)
            {
                float respawnDistance = Vector3.Distance(
                    playerPosition,
                    _player1FallPosition
                );

                bool returnedAboveFallHeight =
                    playerPosition.y > _player1FallDetectionHeight;

                if (returnedAboveFallHeight &&
                    respawnDistance >= _player1RespawnDetectionDistance)
                {
                    _player1RespawnPositionDetected = true;
                    _player1RespawnRecoveryTimer = _player1RespawnRecoveryDelay;

                    if (_debugPlayer1Respawn)
                    {
                        UnityDebug.Log(
                            $"[{nameof(VCameraSetupFollow)}] " +
                            $"Player 1 respawn détecté. " +
                            $"Attente de {_player1RespawnRecoveryDelay:F2}s.",
                            player1
                        );
                    }
                }
            }
            else
            {
                _player1RespawnRecoveryTimer -= Time.deltaTime;

                if (_player1RespawnRecoveryTimer <= 0f)
                    BeginPlayer1CameraRecovery(player1);
            }
        }

        private void FreezePlayer1Camera(Vector3 fallPosition)
        {
            _player1CameraFrozen = true;
            _player1RespawnPositionDetected = false;
            _player1RespawnRecoveryTimer = 0f;

            _respawnRecoveryActive = false;
            _respawnRecoveryVelocity = 0f;

            _player1FallPosition = fallPosition;

            _frozenSplinePosition = _currentSplinePosition;

            _targetSplinePosition = _currentSplinePosition;
            _splineVelocity = 0f;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;

            ClearBlendRailCache();

            if (_debugPlayer1Respawn)
            {
                UnityDebug.LogWarning(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    "Caméra verrouillée : Player 1 est tombé dans le vide. " +
                    $"Position={fallPosition}",
                    this
                );
            }
        }

        private void BeginPlayer1CameraRecovery(Avatar player1)
        {
            _player1CameraFrozen = false;
            _player1RespawnPositionDetected = false;

            _player1LastValidPosition = player1.transform.position;

            _splineVelocity = 0f;
            _targetSplinePosition = _currentSplinePosition;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;

            ClearBlendRailCache();
            ResetGameplayProjection();

            _respawnRecoveryActive = true;
            _respawnRecoveryVelocity = 0f;

            if (_debugPlayer1Respawn)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    "Reprise progressive du suivi après le respawn de Player 1.",
                    player1
                );
            }
        }

        private void UpdateRespawnRecovery()
        {
            if (!_respawnRecoveryActive)
                return;

            if (!TryGetTrackingPoint(out _))
                return;

            float desiredPosition = GetTrackingSplinePosition();

            float smoothTime = _player1RespawnRecoverySmoothTime > 0f
                ? _player1RespawnRecoverySmoothTime
                : _followSmoothTime;

            if (smoothTime <= 0f)
            {
                _currentSplinePosition = desiredPosition;
                _targetSplinePosition = desiredPosition;
                _splineVelocity = 0f;
                _respawnRecoveryActive = false;
                return;
            }

            _currentSplinePosition = Mathf.SmoothDamp(
                _currentSplinePosition,
                desiredPosition,
                ref _respawnRecoveryVelocity,
                smoothTime
            );

            _targetSplinePosition = desiredPosition;

            if (Mathf.Abs(_currentSplinePosition - desiredPosition) <= 0.01f)
            {
                _currentSplinePosition = desiredPosition;
                _targetSplinePosition = desiredPosition;
                _respawnRecoveryActive = false;
                _splineVelocity = 0f;
            }
        }

        // =========================================================
        // MOVEMENT SPACE
        // =========================================================

        private bool TryGetCameraBlend(out MovementSpaceTransitionBlender.BlendResult blend)
        {
            blend = default;

            if (!_focusedTrackingPlayer)
                _focusedTrackingPlayer = GetPlayer1();

            MovementSpace movementSpace = _focusedTrackingPlayer != null
                ? _focusedTrackingPlayer.CurrentMovementSpace
                : null;

            return movementSpace &&
                   movementSpace.TryGetActiveBlendRotation(
                       _focusedTrackingPlayer.gameObject,
                       out blend);
        }

        private Quaternion GetCameraMovementSpaceRotation()
        {
            if (!_focusedTrackingPlayer)
                _focusedTrackingPlayer = GetPlayer1();

            return _focusedTrackingPlayer ? _focusedTrackingPlayer.transform.rotation : Quaternion.identity;
        }

        private void ApplyMovementSpaceToAllPlayers(MovementSpace movementSpace)
        {
            if (!movementSpace)
                return;

            CollectAllPlayers();

            foreach (Avatar avatar in _cachedAvatars)
            {
                if (!avatar)
                    continue;

                MovementSpace previousMovementSpace = avatar.CurrentMovementSpace;

                if (previousMovementSpace && previousMovementSpace != movementSpace)
                {
                    previousMovementSpace.UnregisterPlayer(avatar.gameObject);
                }

                if (avatar.CurrentMovementSpace != movementSpace)
                    movementSpace.RegisterPlayer(avatar.gameObject);

                avatar.SetMovementSpaceRotation(movementSpace.transform.rotation);
            }
        }

        // =========================================================
        // FOLLOW
        // =========================================================

        private void UpdateFollow()
        {
            if (_player1CameraFrozen)
            {
                _currentSplinePosition = _frozenSplinePosition;
                _targetSplinePosition = _frozenSplinePosition;
                _splineVelocity = 0f;

                _autoScrollDolly.CameraPosition = _frozenSplinePosition;
                return;
            }

            if (_respawnRecoveryActive)
            {
                UpdateRespawnRecovery();
                _autoScrollDolly.CameraPosition = _currentSplinePosition;
                return;
            }

            if (!TryGetTrackingPoint(out _))
                return;

            bool hasBlend = TryGetCameraBlend(
                out MovementSpaceTransitionBlender.BlendResult blend
            );

            if (hasBlend && !_previousFrameWasBlend)
                BeginBlendRail(blend);

            _currentBlendActive = hasBlend;

            if (hasBlend)
                UpdateBlendFollow(blend);
            else
                UpdateNormalFollow();

            if (!hasBlend && _previousFrameWasBlend)
                ClearBlendRailCache();

            _previousFrameWasBlend = hasBlend;

            _autoScrollDolly.CameraPosition = _currentSplinePosition;
        }

        private void UpdateNormalFollow()
        {
            _targetSplinePosition = GetTrackingSplinePosition();

            if (_followSmoothTime <= 0f)
            {
                _currentSplinePosition = _targetSplinePosition;
                _splineVelocity = 0f;
                return;
            }

            _currentSplinePosition = Mathf.SmoothDamp(
                _currentSplinePosition,
                _targetSplinePosition,
                ref _splineVelocity,
                _followSmoothTime,
                Mathf.Infinity,
                Time.deltaTime
            );
        }

        private void BeginBlendRail(MovementSpaceTransitionBlender.BlendResult blend)
        {
            _cachedBlendSource = blend.Source;
            _cachedBlendTarget = blend.Target;
            _cachedBlendSourceBoundary = blend.SourceBoundary;
            _cachedBlendTargetBoundary = blend.TargetBoundary;
            _cachedBlendWorldEnd = blend.WorldEnd;

            _cachedBlendStartSplinePosition = _currentSplinePosition;

            _cachedBlendEndSplinePosition = GetBlendSplinePosition(
                blend.WorldEnd
            );

            _blendRailCacheValid = true;
            _targetSplinePosition = _currentSplinePosition;

            if (_debugEnabled)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] Blend Rail | " +
                    $"Start={_cachedBlendStartSplinePosition:F3} | " +
                    $"End={_cachedBlendEndSplinePosition:F3} | " +
                    $"T={blend.Progress:F3}",
                    this
                );
            }
        }

        private void UpdateBlendFollow(MovementSpaceTransitionBlender.BlendResult blend)
        {
            RefreshBlendRailCacheIfNeeded(blend);

            if (!_blendRailCacheValid)
            {
                UpdateNormalFollow();
                return;
            }

            float desiredSplinePosition = Mathf.Lerp(
                _cachedBlendStartSplinePosition,
                _cachedBlendEndSplinePosition,
                Mathf.Clamp01(blend.Progress)
            );

            _targetSplinePosition = _blendTargetMaxSpeed <= 0f
                ? desiredSplinePosition
                : Mathf.MoveTowards(
                    _targetSplinePosition,
                    desiredSplinePosition,
                    _blendTargetMaxSpeed * Time.deltaTime
                );

            if (_blendFollowSmoothTime <= 0f)
            {
                _currentSplinePosition = _targetSplinePosition;
                _splineVelocity = 0f;
                return;
            }

            _currentSplinePosition = Mathf.SmoothDamp(
                _currentSplinePosition,
                _targetSplinePosition,
                ref _splineVelocity,
                _blendFollowSmoothTime,
                Mathf.Infinity,
                Time.deltaTime
            );
        }

        private void RefreshBlendRailCacheIfNeeded(
            MovementSpaceTransitionBlender.BlendResult blend)
        {
            bool newBlend =
                !_blendRailCacheValid ||
                _cachedBlendSource != blend.Source ||
                _cachedBlendTarget != blend.Target ||
                _cachedBlendSourceBoundary != blend.SourceBoundary ||
                _cachedBlendTargetBoundary != blend.TargetBoundary;

            if (newBlend)
            {
                BeginBlendRail(blend);
                return;
            }

            if ((_cachedBlendWorldEnd - blend.WorldEnd).sqrMagnitude <= 0.0001f)
                return;

            _cachedBlendWorldEnd = blend.WorldEnd;
            _cachedBlendEndSplinePosition = GetBlendSplinePosition(blend.WorldEnd);
        }

        private void ClearBlendRailCache()
        {
            _blendRailCacheValid = false;
            _cachedBlendSource = null;
            _cachedBlendTarget = null;
        }

        // =========================================================
        // TRACKING POINT - COLLECTIVE CENTER
        // =========================================================

        /// <summary>
        /// Retourne la moyenne des positions de tous les joueurs actifs.
        /// Le centre de la caméra ne dépend donc plus de Player 1,
        /// ni des extrémités d'une boîte englobante.
        /// </summary>
        private bool TryGetTrackingPoint(out Vector3 trackingPoint)
        {
            trackingPoint = Vector3.zero;

            if (_player1CameraFrozen)
            {
                trackingPoint = _player1LastValidPosition;
                return true;
            }

            // Le focus est mis à jour par GetTrackingSplinePosition().
            // En l'absence de projection initialisée, on utilise Player 1
            // comme référence temporaire.
            if (!_focusedTrackingPlayer)
                _focusedTrackingPlayer = GetPlayer1();

            if (!_focusedTrackingPlayer)
                return false;

            trackingPoint = _focusedTrackingPlayer.transform.position;
            return true;
        }

        // =========================================================
        // GAMEPLAY SPLINE PROJECTION CACHE
        // =========================================================

        private void BuildGameplayProjectionCache()
        {
            if (!_gameplaySplineContainer ||
                _gameplaySplineContainer.Spline == null)
            {
                ClearGameplayProjectionCache();
                return;
            }

            Spline spline = _gameplaySplineContainer.Spline;

            _gameplayProjectionSampleCount = Mathf.Max(
                50,
                _gameplayProjectionSamples
            );

            int arrayLength = _gameplayProjectionSampleCount + 1;

            _gameplayProjectionWorldSamples = new Vector3[arrayLength];
            _gameplayProjectionKnotSamples = new float[arrayLength];

            float totalSampleDistance = 0f;

            for (int i = 0; i <= _gameplayProjectionSampleCount; i++)
            {
                float t = i / (float)_gameplayProjectionSampleCount;

                Vector3 localPosition = spline.EvaluatePosition(t);

                Vector3 worldPosition =
                    _gameplaySplineContainer.transform.TransformPoint(localPosition);

                float knot = SplineUtility.ConvertIndexUnit(
                    spline,
                    t,
                    PathIndexUnit.Normalized,
                    PathIndexUnit.Knot
                );

                _gameplayProjectionWorldSamples[i] = worldPosition;
                _gameplayProjectionKnotSamples[i] = knot;

                if (i > 0)
                {
                    totalSampleDistance += Vector3.Distance(
                        _gameplayProjectionWorldSamples[i - 1],
                        worldPosition
                    );
                }
            }

            _gameplayProjectionAverageSampleSpacing =
                totalSampleDistance / Mathf.Max(1, _gameplayProjectionSampleCount);

            _cachedGameplaySpline = spline;
            _cachedGameplayKnotCount = spline.Count;
            _cachedGameplayLocalToWorldMatrix =
                _gameplaySplineContainer.transform.localToWorldMatrix;

            if (_debugGameplaySpline)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"GameplaySpline cache construit | " +
                    $"Samples={_gameplayProjectionSampleCount} | " +
                    $"Knots={_cachedGameplayKnotCount} | " +
                    $"AverageSpacing={_gameplayProjectionAverageSampleSpacing:F4}",
                    this
                );
            }
        }

        private void ClearGameplayProjectionCache()
        {
            _gameplayProjectionWorldSamples = null;
            _gameplayProjectionKnotSamples = null;

            _gameplayProjectionSampleCount = 0;
            _gameplayProjectionAverageSampleSpacing = 0f;

            _cachedGameplaySpline = null;
            _cachedGameplayKnotCount = 0;
        }

        private bool EnsureGameplayProjectionCache()
        {
            if (!_gameplaySplineContainer ||
                _gameplaySplineContainer.Spline == null)
                return false;

            Spline currentSpline = _gameplaySplineContainer.Spline;

            bool cacheInvalid =
                _gameplayProjectionWorldSamples == null ||
                _gameplayProjectionKnotSamples == null ||
                _cachedGameplaySpline != currentSpline ||
                _cachedGameplayKnotCount != currentSpline.Count ||
                _gameplayProjectionSampleCount != Mathf.Max(50, _gameplayProjectionSamples);

            if (!cacheInvalid)
            {
                Matrix4x4 currentMatrix =
                    _gameplaySplineContainer.transform.localToWorldMatrix;

                if (currentMatrix != _cachedGameplayLocalToWorldMatrix)
                    cacheInvalid = true;
            }

            if (cacheInvalid)
            {
                BuildGameplayProjectionCache();
                ValidateSplineCorrespondence();
                ResetGameplayProjection();
            }

            return _gameplayProjectionWorldSamples != null &&
                   _gameplayProjectionKnotSamples != null &&
                   _gameplayProjectionSampleCount > 0;
        }

        // =========================================================
        // INDIVIDUAL GAMEPLAY SPLINE PROJECTION
        // =========================================================

        private float GetTrackingSplinePosition()
        {
            if (!EnsureGameplayProjectionCache() ||
                !_splineCorrespondenceValid)
                return _currentSplinePosition;

            CollectAllPlayers();

            if (_cachedAvatars.Count == 0)
                return _currentSplinePosition;

            Avatar leadingPlayer = null;
            float leadingKnot = float.MinValue;
            float leadingDistance = 0f;
            int leadingSampleIndex = -1;

            // Chaque joueur conserve son propre historique de projection.
            // Le focus est attribué à celui dont le Knot est le plus élevé.
            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                Avatar movement = _cachedAvatars[i];

                if (!movement)
                    continue;

                if (!_playerProjectionStates.TryGetValue(
                        movement,
                        out PlayerProjectionState state))
                {
                    state = new PlayerProjectionState();
                    _playerProjectionStates.Add(movement, state);
                }

                Vector3 worldPosition = movement.transform.position;

                if (!TryProjectOntoGameplaySpline(
                        worldPosition,
                        state,
                        state.Initialized,
                        _gameplayProjectionSearchWindow,
                        out float gameplayKnot,
                        out float projectionDistance,
                        out int projectedSampleIndex))
                {
                    if (state.Initialized && state.Knot > leadingKnot)
                    {
                        leadingPlayer = movement;
                        leadingKnot = state.Knot;
                        leadingDistance = float.MaxValue;
                        leadingSampleIndex = state.SampleIndex;
                    }

                    continue;
                }

                state.Knot = gameplayKnot;
                state.SampleIndex = projectedSampleIndex;
                state.LastWorldPosition = worldPosition;
                state.Initialized = true;

                if (gameplayKnot > leadingKnot)
                {
                    leadingPlayer = movement;
                    leadingKnot = gameplayKnot;
                    leadingDistance = projectionDistance;
                    leadingSampleIndex = projectedSampleIndex;
                }

                if (_debugGameplaySpline &&
                    projectionDistance > _gameplayProjectionWarningDistance)
                {
                    UnityDebug.LogWarning(
                        $"[{nameof(VCameraSetupFollow)}] " +
                        $"Joueur éloigné de la GameplaySpline. " +
                        $"Player={movement.name} | " +
                        $"Distance={projectionDistance:F2} | " +
                        $"GS Knot={gameplayKnot:F3} | " +
                        $"Sample={projectedSampleIndex}",
                        movement
                    );
                }
            }

            RemoveInactiveProjectionStates();

            if (!leadingPlayer)
                return _currentSplinePosition;

            _focusedTrackingPlayer = leadingPlayer;
            _currentGameplaySplinePosition = leadingKnot;
            _gameplayProjectionInitialized = true;

            if (_debugGameplaySpline)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Hard focus={leadingPlayer.name} | " +
                    $"GS Knot={leadingKnot:F3} | " +
                    $"Distance={leadingDistance:F2} | " +
                    $"Sample={leadingSampleIndex}",
                    leadingPlayer
                );
            }

            return MapGameplayKnotToCameraKnot(_currentGameplaySplinePosition);
        }

        private void RemoveInactiveProjectionStates()
        {
            if (_playerProjectionStates.Count == 0)
                return;

            _playersToRemove.Clear();

            foreach (KeyValuePair<Avatar, PlayerProjectionState> pair
                     in _playerProjectionStates)
            {
                if (pair.Key == null ||
                    !_cachedAvatars.Contains(pair.Key))
                {
                    _playersToRemove.Add(pair.Key);
                }
            }

            for (int i = 0; i < _playersToRemove.Count; i++)
            {
                Avatar player = _playersToRemove[i];

                _playerProjectionStates.Remove(player);
                _leashVelocities.Remove(player);
                _cameraConstraintVelocities.Remove(player);
            }
        }

        private float GetBlendSplinePosition(Vector3 worldPosition)
        {
            if (!EnsureGameplayProjectionCache() ||
                !_splineCorrespondenceValid)
                return _currentSplinePosition;

            // L'extrémité d'un Blend peut se trouver bien au-delà de la
            // progression courante, notamment lors d'un virage serré entre
            // deux Movement Spaces. Pendant le Blend, la progression normale
            // est suspendue : une recherche locale centrée sur
            // currentGameplaySplinePosition peut donc rester bloquée sur
            // l'ancien segment de GS. On projette cette extrémité globalement.
            float centerKnot = _gameplayProjectionInitialized
                ? _currentGameplaySplinePosition
                : 0f;

            if (!TryProjectOntoGameplaySpline(
                    worldPosition,
                    null,
                    false,
                    _blendProjectionSearchWindow,
                    out float gameplayKnot,
                    out float projectionDistance,
                    out _))
            {
                if (_debugGameplaySpline)
                {
                    UnityDebug.LogWarning(
                        $"[{nameof(VCameraSetupFollow)}] " +
                        "Blend endpoint introuvable dans la fenêtre locale. " +
                        $"GS={centerKnot:F3} | WorldEnd={worldPosition}",
                        this
                    );
                }

                return MapGameplayKnotToCameraKnot(centerKnot);
            }

            if (_debugGameplaySpline &&
                projectionDistance > _gameplayProjectionWarningDistance)
            {
                UnityDebug.LogWarning(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Blend endpoint éloigné de la GameplaySpline. " +
                    $"Distance={projectionDistance:F2} | GS Knot={gameplayKnot:F3}",
                    this
                );
            }

            return MapGameplayKnotToCameraKnot(gameplayKnot);
        }

        private bool TryProjectOntoGameplaySpline(
            Vector3 worldPosition,
            PlayerProjectionState state,
            bool useContinuity,
            float searchWindowKnots,
            out float closestKnot,
            out float closestDistance,
            out int closestSampleIndex)
        {
            closestKnot = 0f;
            closestDistance = float.MaxValue;
            closestSampleIndex = -1;

            // Les deux appelants valident/reconstruisent le cache avant
            // d'entrer ici. Ne pas répéter cette validation pour chaque joueur :
            // elle vérifie notamment la matrice du Transform et la Spline.
            if (_cachedGameplaySpline == null ||
                _gameplayProjectionWorldSamples == null ||
                _gameplayProjectionKnotSamples == null)
                return false;

            int sampleCount = _gameplayProjectionSampleCount;

            if (sampleCount <= 0)
                return false;

            Spline spline = _cachedGameplaySpline;

            int centerIndex = 0;
            int searchRadius = sampleCount;

            if (useContinuity && state != null && state.Initialized)
            {
                centerIndex = state.SampleIndex >= 0
                    ? state.SampleIndex
                    : FindNearestProjectionSample(state.Knot);

                float knotRange = Mathf.Max(0.1f, searchWindowKnots);
                float knotCount = Mathf.Max(1, _cachedGameplayKnotCount - 1);

                searchRadius = Mathf.CeilToInt(
                    knotRange / knotCount * sampleCount
                );

                searchRadius = Mathf.Max(2, searchRadius);

                // Ne pas réduire la fenêtre à partir du déplacement monde :
                // l'espacement des échantillons n'est pas uniforme en distance
                // lorsque la spline comporte des courbes serrées ou des tangentes
                // très différentes. Cette réduction pouvait exclure le bon point
                // de projection et faire décrocher le suivi dans les virages.

                searchRadius = Mathf.Min(
                    searchRadius,
                    spline.Closed
                        ? Mathf.Max(2, sampleCount / 2)
                        : sampleCount
                );
            }

            float bestScore = float.MaxValue;
            float bestDistanceSquared = float.MaxValue;

            int firstOffset = useContinuity ? -searchRadius : 0;
            int lastOffset = useContinuity ? searchRadius : sampleCount;

            for (int offset = firstOffset; offset <= lastOffset; offset++)
            {
                int sampleIndex;

                if (useContinuity)
                {
                    sampleIndex = centerIndex + offset;

                    if (spline.Closed)
                    {
                        sampleIndex %= sampleCount;

                        if (sampleIndex < 0)
                            sampleIndex += sampleCount;
                    }
                    else if (sampleIndex < 0 || sampleIndex > sampleCount)
                    {
                        continue;
                    }
                }
                else
                {
                    sampleIndex = offset;
                }

                Vector3 samplePosition =
                    _gameplayProjectionWorldSamples[sampleIndex];

                float distanceSquared = GetHorizontalDistanceSquared(
                    worldPosition,
                    samplePosition
                );

                float progressionPenalty = 0f;

                if (useContinuity)
                {
                    float progressionDistance =
                        Mathf.Abs(offset) *
                        _gameplayProjectionAverageSampleSpacing;

                    progressionPenalty =
                        progressionDistance * _projectionContinuityWeight;

                    progressionPenalty *= progressionPenalty;
                }

                float score = distanceSquared + progressionPenalty;

                if (score >= bestScore)
                    continue;

                bestScore = score;
                bestDistanceSquared = distanceSquared;

                closestKnot = _gameplayProjectionKnotSamples[sampleIndex];
                closestSampleIndex = sampleIndex;
            }

            if (closestSampleIndex < 0)
                return false;

            closestDistance = Mathf.Sqrt(bestDistanceSquared);
            return true;
        }

        private int FindNearestProjectionSample(float knot)
        {
            int sampleCount = _gameplayProjectionSampleCount;

            if (sampleCount <= 0 ||
                _gameplayProjectionKnotSamples == null)
                return 0;

            int low = 0;
            int high = sampleCount;

            while (low < high)
            {
                int middle = (low + high) / 2;

                if (_gameplayProjectionKnotSamples[middle] < knot)
                    low = middle + 1;
                else
                    high = middle;
            }

            if (low <= 0)
                return 0;

            if (low >= sampleCount)
                return sampleCount;

            float lowerDifference = Mathf.Abs(
                _gameplayProjectionKnotSamples[low - 1] - knot
            );

            float upperDifference = Mathf.Abs(
                _gameplayProjectionKnotSamples[low] - knot
            );

            return lowerDifference <= upperDifference
                ? low - 1
                : low;
        }

        private static float GetHorizontalDistanceSquared(
            Vector3 first,
            Vector3 second)
        {
            float dx = first.x - second.x;
            float dz = first.z - second.z;

            return dx * dx + dz * dz;
        }

        // =========================================================
        // GAMEPLAY KNOT -> CAMERA KNOT
        // =========================================================

        private float MapGameplayKnotToCameraKnot(float gameplayKnot)
        {
            if (!_splineCorrespondenceValid ||
                !_cameraSplineContainer)
                return _currentSplinePosition;

            int cameraKnotCount = _cameraSplineContainer.Spline.Count;

            if (cameraKnotCount <= 1)
                return 0f;

            return Mathf.Clamp(
                gameplayKnot,
                0f,
                cameraKnotCount - 1f
            );
        }

        private void ResetGameplayProjection()
        {
            _gameplayProjectionInitialized = false;
            _currentGameplaySplinePosition = 0f;

            foreach (PlayerProjectionState state in _playerProjectionStates.Values)
            {
                state.Knot = 0f;
                state.SampleIndex = -1;
                state.LastWorldPosition = Vector3.zero;
                state.Initialized = false;
            }
        }

        /// <summary>
        /// Rebuilds the camera follow state after players have been teleported.
        /// Called while the screen is still faded to black so the camera snaps
        /// to the new player positions instead of travelling from the old area.
        /// </summary>
        public void NotifyPlayersTeleported()
        {
            _player1CameraFrozen = false;
            _player1RespawnPositionDetected = false;
            _respawnRecoveryActive = false;
            _respawnRecoveryVelocity = 0f;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;
            ClearBlendRailCache();

            _splineVelocity = 0f;
            _horizontalCorrectionVelocity = 0f;
            _cameraReferenceInitialized = false;

            _focusedTrackingPlayer = null;
            _playerProjectionStates.Clear();
            ResetGameplayProjection();

            CollectAllPlayers();

            if (!_splineCorrespondenceValid || _cachedAvatars.Count == 0)
                return;

            float destinationSplinePosition = GetTrackingSplinePosition();

            _currentSplinePosition = destinationSplinePosition;
            _targetSplinePosition = destinationSplinePosition;
            _splineVelocity = 0f;

            if (_autoScrollDolly != null)
                _autoScrollDolly.CameraPosition = destinationSplinePosition;

            InitializeCameraReference();
            ApplyMovementSpaceCameraRotationImmediate();

            if (_debugEnabled)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] Camera follow state reset after player teleport. " +
                    $"SplinePosition={destinationSplinePosition:F3}.",
                    this
                );
            }
        }

        private void ValidateSplineCorrespondence()
        {
            if (!_gameplaySplineContainer ||
                !_cameraSplineContainer)
            {
                _splineCorrespondenceValid = false;
                return;
            }

            int gameplayCount = _gameplaySplineContainer.Spline.Count;
            int cameraCount = _cameraSplineContainer.Spline.Count;

            if (gameplayCount != cameraCount)
            {
                _splineCorrespondenceValid = false;

                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    "Correspondance GS / CS impossible : " +
                    "les Splines doivent avoir exactement le même nombre de Knots. " +
                    $"GS={gameplayCount} | CS={cameraCount}.",
                    this
                );

                return;
            }

            _splineCorrespondenceValid = true;

            UnityDebug.Log(
                $"[{nameof(VCameraSetupFollow)}] " +
                $"Correspondance GS / CS validée : {gameplayCount} Knots.",
                this
            );
        }

        // =========================================================
        // CAMERA ROTATION
        // =========================================================

        private Transform GetAutoScrollRotationRoot()
        {
            if (_autoScrollRotationRoot)
                return _autoScrollRotationRoot;

            return _autoScrollCamera
                ? _autoScrollCamera.transform
                : null;
        }

        private void InitializeCameraReference()
        {
            if (!_autoScrollCamera ||
                !HasValidAvatar())
                return;

            Quaternion movementSpaceRotation =
                GetCameraMovementSpaceRotation();

            Transform rotationRoot = GetAutoScrollRotationRoot();

            _cameraRotationOffsetFromMovementSpace =
                Quaternion.Inverse(movementSpaceRotation) *
                rotationRoot.rotation;

            _currentHorizontalCorrection = 0f;
            _horizontalCorrectionVelocity = 0f;

            _cameraReferenceInitialized = true;
        }

        private void UpdateAutoScrollCameraRotation()
        {
            if (!_autoScrollCamera || _player1CameraFrozen || !HasValidAvatar())
                return;



            if (!_cameraReferenceInitialized)
                InitializeCameraReference();

            Quaternion movementSpaceRotation =
                GetCameraMovementSpaceRotation();

            Quaternion baseRotation =
                movementSpaceRotation *
                _cameraRotationOffsetFromMovementSpace;

            float targetCorrection = 0f;

            if (_framingCorrectionEnabled &&
                TryGetTrackingPoint(out Vector3 trackingPoint))
            {
                Vector3 framingPoint =
                    trackingPoint + _framingTargetOffset;

                if (TryGetHorizontalViewportPosition(
                        baseRotation,
                        framingPoint,
                        out float viewportX))
                {
                    targetCorrection =
                        GetHorizontalScreenError(viewportX) *
                        _maxHorizontalCorrectionAngle;
                }
            }

            if (_currentBlendActive)
                targetCorrection *= _framingMultiplierDuringBlend;

            if (_horizontalCorrectionSmoothTime <= 0f)
            {
                _currentHorizontalCorrection = targetCorrection;
                _horizontalCorrectionVelocity = 0f;
            }
            else
            {
                _currentHorizontalCorrection = Mathf.SmoothDampAngle(
                    _currentHorizontalCorrection,
                    targetCorrection,
                    ref _horizontalCorrectionVelocity,
                    _horizontalCorrectionSmoothTime,
                    Mathf.Infinity,
                    Time.deltaTime
                );
            }

            Vector3 rotationAxis = movementSpaceRotation * Vector3.up;

            GetAutoScrollRotationRoot().rotation =
                Quaternion.AngleAxis(
                    _currentHorizontalCorrection,
                    rotationAxis
                ) * baseRotation;
        }

        private bool TryGetHorizontalViewportPosition(
            Quaternion baseRotation,
            Vector3 worldPoint,
            out float viewportX)
        {
            viewportX = _desiredViewportX;

            Vector3 localDirection =
                Quaternion.Inverse(baseRotation) *
                (worldPoint - _autoScrollCamera.transform.position);

            if (localDirection.z <= 0.001f)
                return false;

            float aspect =
                _outputCamera && _outputCamera.aspect > 0f
                    ? _outputCamera.aspect
                    : 16f / 9f;

            float verticalFov =
                Mathf.Clamp(
                    _autoScrollCamera.Lens.FieldOfView,
                    1f,
                    179f
                ) * Mathf.Deg2Rad;

            float tanHalfHorizontalFov =
                Mathf.Tan(verticalFov * 0.5f) * aspect;

            if (tanHalfHorizontalFov <= 0.0001f)
                return false;

            viewportX =
                0.5f +
                localDirection.x /
                (localDirection.z * tanHalfHorizontalFov) *
                0.5f;

            return true;
        }

        private float GetHorizontalScreenError(float viewportX)
        {
            float left = _desiredViewportX - _horizontalDeadZoneHalfWidth;
            float right = _desiredViewportX + _horizontalDeadZoneHalfWidth;

            if (viewportX >= left && viewportX <= right)
                return 0f;

            if (viewportX > right)
            {
                return Mathf.Clamp01(
                    (viewportX - right) /
                    Mathf.Max(0.001f, 1f - right)
                );
            }

            return -Mathf.Clamp01(
                (left - viewportX) /
                Mathf.Max(0.001f, left)
            );
        }

        private void ApplyMovementSpaceCameraRotationImmediate()
        {
            if (!_autoScrollCamera || _player1CameraFrozen || !HasValidAvatar())
                return;

            if (!_cameraReferenceInitialized)
                InitializeCameraReference();

            _currentHorizontalCorrection = 0f;
            _horizontalCorrectionVelocity = 0f;

            GetAutoScrollRotationRoot().rotation =
                GetCameraMovementSpaceRotation() *
                _cameraRotationOffsetFromMovementSpace;
        }

        // =========================================================
        // MULTIPLAYER CAMERA CONSTRAINT
        // =========================================================

        /// <summary>
        /// Contraint tous les joueurs dans les limites relatives à la caméra.
        /// La correction est calculée en viewport et conserve la profondeur
        /// caméra du personnage.
        ///
        /// Cette méthode est utilisée uniquement en multijoueur.
        /// </summary>
        private void ConstrainAllPlayersToCamera()
        {
            if (!_constrainAllPlayersToCamera || _combatMode || _cachedAvatars.Count <= 1)
                return;

            if (!_outputCamera)
                _outputCamera = Camera.main;

            if (!_outputCamera || !_outputCamera.isActiveAndEnabled)
                return;

            float minX = -_cameraBoundaryOffsetLeft;
            float maxX = 1f + _cameraBoundaryOffsetRight;

            float minY = -_cameraBoundaryOffsetBottom;
            float maxY = 1f + _cameraBoundaryOffsetTop;

            float fixedDeltaTime = Time.fixedDeltaTime;

            // Tous les joueurs sont traités, y compris Player 1.
            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                Avatar movement = _cachedAvatars[i];

                if (!movement)
                    continue;

                Vector3 worldPosition = movement.transform.position;
                Vector3 targetPosition = worldPosition + _framingTargetOffset;

                Vector3 viewportPosition =
                    _outputCamera.WorldToViewportPoint(targetPosition);

                if (viewportPosition.z <= _outputCamera.nearClipPlane + 0.05f)
                {
                    _cameraConstraintVelocities.Remove(movement);
                    continue;
                }

                float correctedX = Mathf.Clamp(
                    viewportPosition.x,
                    minX,
                    maxX
                );

                float correctedY = Mathf.Clamp(
                    viewportPosition.y,
                    minY,
                    maxY
                );

                bool outsideHorizontal =
                    !Mathf.Approximately(correctedX, viewportPosition.x);

                bool outsideVertical =
                    !Mathf.Approximately(correctedY, viewportPosition.y);

                if (!outsideHorizontal && !outsideVertical)
                {
                    _cameraConstraintVelocities.Remove(movement);
                    continue;
                }

                Vector3 correctedViewportPosition = new Vector3(
                    correctedX,
                    correctedY,
                    viewportPosition.z
                );

                Vector3 correctedTargetPosition =
                    _outputCamera.ViewportToWorldPoint(correctedViewportPosition);

                Vector3 correctedWorldPosition =
                    correctedTargetPosition - _framingTargetOffset;

                Vector3 correction =
                    correctedWorldPosition - worldPosition;

                correction = SmoothCorrection(
                    movement,
                    correction,
                    _cameraConstraintVelocities,
                    _cameraConstraintSmoothTime,
                    _cameraConstraintMaxCorrectionSpeed,
                    fixedDeltaTime
                );

                if (correction.sqrMagnitude <= 0.000001f)
                    continue;

                ApplyAvatarMovement(movement, correction);

                if (_debugCameraConstraint && _debugEnabled)
                {
                    UnityDebug.Log(
                        $"[{nameof(VCameraSetupFollow)}] SCREEN WALL | " +
                        $"Player={movement.name} | " +
                        $"Index={i} | " +
                        $"Viewport={viewportPosition} | " +
                        $"Limits=({minX:F2},{maxX:F2},{minY:F2},{maxY:F2}) | " +
                        $"Correction={correction}",
                        movement
                    );
                }
            }
        }

        // =========================================================
        // GIZMOS
        // =========================================================

        private void OnDrawGizmos()
        {
            if (!_drawCameraConstraintGizmos)
                return;

            DrawCameraConstraintGizmos();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_drawCameraConstraintGizmos ||
                _drawCameraConstraintGizmosAlways)
                return;

            DrawCameraConstraintGizmos();
        }

        private Camera ResolveCameraForGizmos()
        {
            if (_outputCamera != null)
                return _outputCamera;

            if (Camera.main != null)
                return Camera.main;

            Camera[] cameras = Camera.allCameras;

            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null &&
                    cameras[i].enabled &&
                    cameras[i].gameObject.activeInHierarchy)
                    return cameras[i];
            }

            return GetComponentInChildren<Camera>(true);
        }

        private void DrawCameraConstraintGizmos()
        {
            Camera cameraToDraw = ResolveCameraForGizmos();

            if (cameraToDraw == null)
            {
#if UNITY_EDITOR
                Handles.color = Color.red;
                Handles.Label(
                    transform.position,
                    "VCameraSetupFollow: NO OUTPUT CAMERA FOUND"
                );
#endif
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(transform.position, 0.75f);
                return;
            }

            Transform cameraTransform = cameraToDraw.transform;

            Vector3 cameraPosition = cameraTransform.position;
            Vector3 cameraRight = cameraTransform.right;
            Vector3 cameraUp = cameraTransform.up;
            Vector3 cameraForward = cameraTransform.forward;

            float referenceDepth = Mathf.Max(
                cameraToDraw.nearClipPlane + 0.1f,
                _debugBoundsReferenceDepth
            );

            DrawBoundsAtDepth(
                cameraToDraw,
                cameraPosition,
                cameraRight,
                cameraUp,
                cameraForward,
                referenceDepth,
                "CAMERA REFERENCE",
                Mathf.Max(0.01f, _debugBoundsVisualScale)
            );

            float markerSize = Mathf.Max(0.2f, referenceDepth * 0.025f);

            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(cameraPosition, markerSize);

            Gizmos.DrawLine(
                cameraPosition,
                cameraPosition + cameraForward * referenceDepth
            );

#if UNITY_EDITOR
            if (_drawDebugBoundsLabels)
            {
                Handles.color = Color.white;
                Handles.Label(
                    cameraPosition + cameraUp * markerSize * 2f,
                    $"OUTPUT CAMERA: {cameraToDraw.name}\nDepth: {referenceDepth:F1}"
                );
            }
#endif

            if (!Application.isPlaying ||
                !_drawBoundsAtEachPlayerDepth)
                return;

            CollectAllPlayers();

            for (int i = 0; i < _cachedAvatars.Count; i++)
            {
                Avatar movement = _cachedAvatars[i];

                if (movement == null)
                    continue;

                Vector3 targetPosition =
                    movement.transform.position + _framingTargetOffset;

                float playerDepth = Vector3.Dot(
                    targetPosition - cameraPosition,
                    cameraForward
                );

                Gizmos.color =
                    playerDepth <= cameraToDraw.nearClipPlane
                        ? Color.red
                        : Color.magenta;

                Gizmos.DrawWireSphere(targetPosition, markerSize * 0.75f);

                if (playerDepth > cameraToDraw.nearClipPlane)
                {
                    DrawBoundsAtDepth(
                        cameraToDraw,
                        cameraPosition,
                        cameraRight,
                        cameraUp,
                        cameraForward,
                        playerDepth,
                        $"PLAYER {i} DEPTH",
                        Mathf.Max(0.01f, _debugBoundsVisualScale)
                    );
                }
            }
        }

        private void DrawBoundsAtDepth(
            Camera cameraToDraw,
            Vector3 cameraPosition,
            Vector3 cameraRight,
            Vector3 cameraUp,
            Vector3 cameraForward,
            float depth,
            string label,
            float visualScale)
        {
            float halfHeight;
            float halfWidth;

            if (cameraToDraw.orthographic)
            {
                halfHeight = cameraToDraw.orthographicSize;
                halfWidth = halfHeight * cameraToDraw.aspect;
            }
            else
            {
                halfHeight = depth *
                    Mathf.Tan(
                        cameraToDraw.fieldOfView *
                        0.5f * Mathf.Deg2Rad
                    );

                halfWidth = halfHeight * cameraToDraw.aspect;
            }

            halfHeight *= visualScale;
            halfWidth *= visualScale;

            Vector3 planeCenter =
                cameraPosition + cameraForward * depth;

            DrawCameraConstraintRectangle(
                planeCenter,
                cameraRight,
                cameraUp,
                halfWidth,
                halfHeight,
                Color.cyan
            );

            float left = -_cameraBoundaryOffsetLeft;
            float right = 1f + _cameraBoundaryOffsetRight;
            float bottom = -_cameraBoundaryOffsetBottom;
            float top = 1f + _cameraBoundaryOffsetTop;

            float safeHalfWidth =
                halfWidth * (right - left);

            float safeHalfHeight =
                halfHeight * (top - bottom);

            Vector3 boundaryCenter =
                planeCenter +
                cameraRight * (halfWidth * (left + right - 1f)) +
                cameraUp * (halfHeight * (bottom + top - 1f));

            DrawCameraConstraintRectangle(
                boundaryCenter,
                cameraRight,
                cameraUp,
                safeHalfWidth * 0.5f,
                safeHalfHeight * 0.5f,
                Color.green
            );

            if (_drawDebugBoundsMarkers)
            {
                float marker = Mathf.Max(0.08f, depth * 0.008f);

                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(planeCenter, marker);

                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(
                    planeCenter +
                    cameraRight * safeHalfWidth +
                    cameraUp * safeHalfHeight,
                    marker
                );
            }

#if UNITY_EDITOR
            if (_drawDebugBoundsLabels)
            {
                Handles.color = Color.cyan;
                Handles.Label(
                    planeCenter,
                    $"{label} - VISIBLE\n" +
                    $"Depth: {depth:F1} | " +
                    $"Half: {halfWidth:F1} x {halfHeight:F1}"
                );

                Handles.color = Color.green;
                Handles.Label(
                    boundaryCenter + cameraUp * safeHalfHeight * 0.5f,
                    $"CAMERA WALLS\n" +
                    $"L: {_cameraBoundaryOffsetLeft:+0.00;-0.00;0.00} | " +
                    $"R: {_cameraBoundaryOffsetRight:+0.00;-0.00;0.00}\n" +
                    $"B: {_cameraBoundaryOffsetBottom:+0.00;-0.00;0.00} | " +
                    $"T: {_cameraBoundaryOffsetTop:+0.00;-0.00;0.00}"
                );
            }
#endif
        }

        private static void DrawCameraConstraintRectangle(
            Vector3 center,
            Vector3 right,
            Vector3 up,
            float halfWidth,
            float halfHeight,
            Color color)
        {
            Vector3 topLeft =
                center - right * halfWidth + up * halfHeight;

            Vector3 topRight =
                center + right * halfWidth + up * halfHeight;

            Vector3 bottomRight =
                center + right * halfWidth - up * halfHeight;

            Vector3 bottomLeft =
                center - right * halfWidth - up * halfHeight;

            Gizmos.color = color;

            Gizmos.DrawLine(topLeft, topRight);
            Gizmos.DrawLine(topRight, bottomRight);
            Gizmos.DrawLine(bottomRight, bottomLeft);
            Gizmos.DrawLine(bottomLeft, topLeft);
        }


        // =========================================================
        // GROUP FRAMING / DYNAMIC FOV
        // =========================================================

        private void UpdateGroupFraming()
        {
            if (!_autoScrollCamera || _combatMode || _player1CameraFrozen)
                return;

            CollectAllPlayers();

            // En solo, le FOV revient à sa valeur de base/minimale.
            if (_cachedAvatars.Count <= 1 ||
                !_groupFramingEnabled)
            {
                float soloFov = Mathf.Clamp(
                    _baseAutoScrollFov,
                    _minGroupFieldOfView,
                    _maxGroupFieldOfView
                );

                SmoothGroupFov(soloFov);
                return;
            }

            float aspect =
                _outputCamera && _outputCamera.aspect > 0f
                    ? _outputCamera.aspect
                    : 16f / 9f;

            Transform cameraTransform = _autoScrollCamera.transform;

            float requiredTangent = 0f;

            foreach (Avatar movement in _cachedAvatars)
            {
                if (!movement)
                    continue;

                Vector3 worldPosition =
                    movement.transform.position + _framingTargetOffset;

                Vector3 localPosition =
                    cameraTransform.InverseTransformPoint(worldPosition);

                if (localPosition.z <= 0.01f)
                    continue;

                float verticalTangent =
                    Mathf.Abs(localPosition.y) / localPosition.z;

                float horizontalTangent =
                    Mathf.Abs(localPosition.x) /
                    (localPosition.z * aspect);

                requiredTangent = Mathf.Max(
                    requiredTangent,
                    verticalTangent,
                    horizontalTangent
                );
            }

            float requiredFov = _minGroupFieldOfView;

            if (requiredTangent > 0f)
            {
                float requiredHalfFov =
                    Mathf.Atan(requiredTangent * _groupFramingMargin);

                requiredFov = Mathf.Max(
                    _minGroupFieldOfView,
                    requiredHalfFov * 2f * Mathf.Rad2Deg
                );
            }

            requiredFov = Mathf.Clamp(
                requiredFov,
                _minGroupFieldOfView,
                _maxGroupFieldOfView
            );

            SmoothGroupFov(requiredFov);
        }

        private void SmoothGroupFov(float requiredFov)
        {
            if (_groupFovSmoothTime <= 0f)
            {
                _currentGroupFov = requiredFov;
                _groupFovVelocity = 0f;
            }
            else
            {
                _currentGroupFov = Mathf.SmoothDamp(
                    _currentGroupFov,
                    requiredFov,
                    ref _groupFovVelocity,
                    _groupFovSmoothTime,
                    Mathf.Infinity,
                    Time.deltaTime
                );
            }

            _autoScrollCamera.Lens.FieldOfView = _currentGroupFov;
        }

        // =========================================================
        // COMBAT CONTAINERS
        // =========================================================

        /// <summary>
        /// Called by CombatManager when the camera rail reaches a configured knot.
        /// This method only handles camera/gameplay presentation; CombatManager
        /// remains responsible for activating the encounter itself.
        /// </summary>
        public void BeginCombatPresentation(CombatContainer container)
        {
            if (!container || _combatMode)
                return;

            Avatar player1 = GetPlayer1();
            _movementSpaceBeforeCombat = player1 ? player1.CurrentMovementSpace : null;

            _currentCombatContainer = container;

            _combatMode = true;
            SetCombatStem(true);

            _currentSplinePosition = container.KnotIndex;
            _targetSplinePosition = _currentSplinePosition;
            _splineVelocity = 0f;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;
            ClearBlendRailCache();

            _autoScrollDolly.CameraPosition = _currentSplinePosition;

            ApplyCombatPreset(container);
            ApplyCameraState();

            QueueCombatShake(container.StartShakePreset, container.StartShakeDelay);

            if (_debugEnabled)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Présentation du combat : {container.name}.",
                    container
                );
            }
        }

        /// <summary>
        /// Called by CombatManager when the active CombatContainer completes.
        /// </summary>
        public void EndCombatPresentation(CombatContainer completedContainer)
        {
            if (!_combatMode)
                return;

            if (_currentCombatContainer &&
                completedContainer != _currentCombatContainer)
                return;

            if (!completedContainer)
                completedContainer = _currentCombatContainer;

            SetCombatStem(false);

            MovementSpace nextMovementSpace = completedContainer &&
                                               completedContainer.NextMovementSpace
                ? completedContainer.NextMovementSpace
                : _movementSpaceBeforeCombat;

            if (nextMovementSpace)
            {
                ApplyMovementSpaceToAllPlayers(nextMovementSpace);
            }
            else
            {
                UnityDebug.LogWarning(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    "Aucun Movement Space disponible à la sortie du combat.",
                    this
                );
            }

            _movementSpaceBeforeCombat = null;
            _currentCombatContainer = null;

            _combatMode = false;

            _currentSplinePosition = _autoScrollDolly.CameraPosition;
            _targetSplinePosition = _currentSplinePosition;
            _splineVelocity = 0f;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;
            ClearBlendRailCache();

            ApplyCameraState();

            _currentHorizontalCorrection = 0f;
            _horizontalCorrectionVelocity = 0f;

            ApplyMovementSpaceCameraRotationImmediate();

            if (completedContainer)
            {
                QueueCombatShake(
                    completedContainer.EndShakePreset,
                    completedContainer.EndShakeDelay
                );

                if (_debugEnabled)
                {
                    UnityDebug.Log(
                        $"[{nameof(VCameraSetupFollow)}] " +
                        $"Combat terminé : {completedContainer.name}.",
                        completedContainer
                    );
                }
            }
        }

        private void ApplyCombatPreset(CombatContainer container)
        {
            if (!container)
                return;

            VCameraPresetSO presetSo = container.CameraPreset;

            if (container.CombatCenter && presetSo)
            {
                Vector3 cameraPosition =
                    container.CombatCenter.TransformPoint(presetSo.CameraOffset);

                Quaternion cameraRotation =
                    container.CombatCenter.rotation *
                    Quaternion.Euler(presetSo.CameraRotation);

                _combatCamera.ForceCameraPosition(
                    cameraPosition,
                    cameraRotation
                );
            }

            // MovementSpace owns cached world/local bounds. Its Transform must
            // remain stable at runtime; the Avatar adopts the authored space rotation.
            // VCameraPresetSO.MovementSpaceRotation is intentionally not applied here:
            // rotating the MovementSpace Transform would invalidate its cached bounds.
            if (container.CombatMovementSpace)
                ApplyMovementSpaceToAllPlayers(container.CombatMovementSpace);

            if (presetSo)
                _combatCamera.Lens.FieldOfView = presetSo.FieldOfView;
        }

        private void ApplyInitialMovementSpace()
        {
            if (_initialMovementSpace != null)
                ApplyMovementSpaceToAllPlayers(_initialMovementSpace);
        }

        private void EndCombat()
        {
            if (!_combatMode)
                return;

            CombatContainer completedContainer = _currentCombatContainer;

            SetCombatStem(false);

            MovementSpace nextMovementSpace = completedContainer &&
                                               completedContainer.NextMovementSpace
                ? completedContainer.NextMovementSpace
                : _movementSpaceBeforeCombat;

            if (nextMovementSpace)
            {
                ApplyMovementSpaceToAllPlayers(nextMovementSpace);
            }
            else
            {
                UnityDebug.LogWarning(
                    "Aucun Movement Space disponible à la sortie du combat.",
                    this
                );
            }

            _movementSpaceBeforeCombat = null;
            _currentCombatContainer = null;

            _combatMode = false;

            _currentSplinePosition = _autoScrollDolly.CameraPosition;
            _targetSplinePosition = _currentSplinePosition;
            _splineVelocity = 0f;

            _previousFrameWasBlend = false;
            _currentBlendActive = false;
            ClearBlendRailCache();

            ApplyCameraState();

            _currentHorizontalCorrection = 0f;
            _horizontalCorrectionVelocity = 0f;

            ApplyMovementSpaceCameraRotationImmediate();

            if (completedContainer)
            {
                QueueCombatShake(
                    completedContainer.EndShakePreset,
                    completedContainer.EndShakeDelay
                );

                if (_debugEnabled)
                {
                    UnityDebug.Log(
                        $"[{nameof(VCameraSetupFollow)}] " +
                        $"Combat terminé : {completedContainer.name}.",
                        completedContainer
                    );
                }
            }
        }

        // =========================================================
        // CAMERA SHAKE
        // =========================================================

        private void QueueCombatShake(
            VCameraShakePresetSO presetSo,
            float delay)
        {
            if (!presetSo)
                return;

            if (_pendingCombatShake != null)
                StopCoroutine(_pendingCombatShake);

            _pendingCombatShake = StartCoroutine(
                PlayCombatShake(presetSo, Mathf.Max(0f, delay))
            );
        }

        private IEnumerator PlayCombatShake(
            VCameraShakePresetSO presetSo,
            float delay)
        {
            yield return null;

            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            _pendingCombatShake = null;

            if (!presetSo)
                yield break;

            if (!CameraShakeManager.HasInstance)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Impossible de jouer '{presetSo.name}' : " +
                    "aucun CameraShakeManager actif.",
                    this
                );

                yield break;
            }

            CameraShakeManager.PlayShake(presetSo);

            if (_debugEnabled)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Combat Shake joué : {presetSo.name} | " +
                    $"Delay={delay:F2}s",
                    this
                );
            }
        }

        // =========================================================
        // VALIDATION
        // =========================================================

        private bool ValidateReferences()
        {
            bool valid = true;

            if (_autoScrollCamera == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] Auto Scroll Camera non assignée.",
                    this
                );
                valid = false;
            }

            if (_combatCamera == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] Combat Camera non assignée.",
                    this
                );
                valid = false;
            }

            if (_autoScrollDolly == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] Auto Scroll Dolly non assigné.",
                    this
                );
                valid = false;
            }

            if (_gameplaySplineContainer == null)
            {
                UnityDebug.LogError(
                    $"[{nameof(VCameraSetupFollow)}] GameplaySpline non assignée.",
                    this
                );
                valid = false;
            }

            RefreshAvatars();

            if (!HasValidAvatar())
            {
                UnityDebug.LogWarning(
                    $"[{nameof(VCameraSetupFollow)}] Aucun Avatar actif trouvé dans la scène.",
                    this
                );
            }

            return valid;
        }

        // =========================================================
        // COMBAT AUDIO STEM
        // =========================================================

        private void SetCombatStem(bool on)
        {
            if (!_useCombatStem)
                return;

            RhythmManager rhythm = RhythmManager.Instance;

            if (!rhythm ||
                !rhythm.IsReady ||
                rhythm.CurrentAudioMode != RhythmManager.AudioMode.StemSystem)
                return;

            rhythm.SetStem(_combatStemId, on);

            if (_debugEnabled)
            {
                UnityDebug.Log(
                    $"[{nameof(VCameraSetupFollow)}] " +
                    $"Combat stem '{_combatStemId}' : " +
                    $"{(on ? "ON" : "OFF")}.",
                    this
                );
            }
        }

        // =========================================================
        // COMBAT CONTAINER VALIDATION
        // =========================================================

        // =========================================================
        // CAMERA STATE
        // =========================================================

        private void ApplyCameraState()
        {
            _autoScrollCamera.Priority.Value = _combatMode ? 0 : 10;
            _combatCamera.Priority.Value = _combatMode ? 10 : 0;

            if (_combatMode)
                _combatCamera.Prioritize();
            else
                _autoScrollCamera.Prioritize();
        }

    }
}