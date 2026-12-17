using System.Collections;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Camera;
using SynthOfRage.Scripts.Gameplay.Managers;
using UnityEngine;
using UnityEngine.Serialization;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement.Triggers
{
    /// <summary>
    /// Teleports active Avatars to a destination after fading the screen to black.
    /// Each Avatar is transferred to the destination MovementSpace before the
    /// fade is removed. VCameraSetupFollow is then notified to rebuild its
    /// player projection and camera blend state.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class PlayersTeleportTrigger : MonoBehaviour
    {
        public enum DetectionMode
        {
            [InspectorName("All Players Inside")]
            AllPlayersInside,

            [InspectorName("First Player Enters")]
            FirstPlayerEnters
        }

        [FormerlySerializedAs("playerManager")]
        [Header("References")]
        [SerializeField] private PlayerManager _playerManager;
        [FormerlySerializedAs("triggerVolume")] [SerializeField] private Collider _triggerVolume;
        [FormerlySerializedAs("screenFade")] [SerializeField] private CanvasGroup _screenFade;
        [FormerlySerializedAs("cameraSetup")] [SerializeField] private VCameraSetupFollow _cameraSetup;

        [FormerlySerializedAs("detectionMode")]
        [Header("Detection")]
        [SerializeField] private DetectionMode _detectionMode = DetectionMode.AllPlayersInside;
        [FormerlySerializedAs("detectionRefreshInterval")] [SerializeField, Min(0.02f)] private float _detectionRefreshInterval = 0.05f;
        [FormerlySerializedAs("boundsTolerance")] [SerializeField, Min(0f)] private float _boundsTolerance = 0.02f;

        [FormerlySerializedAs("destination")]
        [Header("Destination")]
        [Tooltip("Fallback destination used when no per-player destination point is assigned.")]
        [SerializeField] private Transform _destination;
        [FormerlySerializedAs("destinationPoints")]
        [Tooltip("Optional destination points, in PlayerManager order. Missing entries use Destination.")]
        [SerializeField] private Transform[] _destinationPoints;
        [FormerlySerializedAs("destinationMovementSpace")]
        [Tooltip("MovementSpace assigned to every teleported Avatar. If empty, it is searched on Destination or its parents.")]
        [SerializeField] private MovementSpace _destinationMovementSpace;

        [FormerlySerializedAs("fadeOutDuration")]
        [Header("Screen Fade")]
        [SerializeField, Min(0f)] private float _fadeOutDuration = 0.35f;
        [FormerlySerializedAs("blackScreenDuration")] [SerializeField, Min(0f)] private float _blackScreenDuration = 0.15f;
        [FormerlySerializedAs("fadeInDuration")] [SerializeField, Min(0f)] private float _fadeInDuration = 0.35f;
        [FormerlySerializedAs("useUnscaledTime")] [SerializeField] private bool _useUnscaledTime = true;

        [FormerlySerializedAs("triggerOnce")]
        [Header("Behaviour")]
        [SerializeField] private bool _triggerOnce = true;
        [FormerlySerializedAs("requireAllPlayersToBeValid")] [SerializeField] private bool _requireAllPlayersToBeValid = true;

        [FormerlySerializedAs("showDebugLogs")]
        [Header("Debug")]
        [SerializeField] private bool _showDebugLogs = true;

        private readonly List<Avatar> _activePlayers = new();
        private readonly List<Avatar> _playersToTeleport = new();
        private readonly HashSet<Avatar> _uniquePlayers = new();

        private float _nextDetectionTime;
        private bool _hasTriggered;
        private bool _teleportInProgress;

        private void Awake()
        {
            if (_triggerVolume == null)
                _triggerVolume = GetComponent<Collider>();

            if (_triggerVolume != null)
                _triggerVolume.isTrigger = true;

            if (_destinationMovementSpace == null && _destination != null)
            {
                _destinationMovementSpace = _destination.GetComponent<MovementSpace>();
                if (_destinationMovementSpace == null)
                    _destinationMovementSpace = _destination.GetComponentInParent<MovementSpace>();
            }

            if (_screenFade != null)
                _screenFade.alpha = 0f;

            if (_triggerVolume == null)
                UnityEngine.Debug.LogError($"[{nameof(PlayersTeleportTrigger)}] {name}: no Collider found.", this);
            else if (!_triggerVolume.isTrigger)
                UnityEngine.Debug.LogWarning($"[{nameof(PlayersTeleportTrigger)}] {name}: Collider was not a trigger; enabling isTrigger.", this);
        }

        private void OnEnable()
        {
            _nextDetectionTime = 0f;
        }

        [FormerlySerializedAs("logTriggerStay")]
        [Header("Trigger Callback Debug")]
        [SerializeField] private bool _logTriggerStay;

        private void OnTriggerEnter(Collider other)
        {
            if (!_showDebugLogs)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            CharacterController controller = other.GetComponentInParent<CharacterController>();

            UnityEngine.Debug.Log(
                $"[{nameof(PlayersTeleportTrigger)}] OnTriggerEnter | " +
                $"Other: {GetHierarchyPath(other.transform)} | " +
                $"Avatar: {(avatar != null ? GetHierarchyPath(avatar.transform) : "NOT FOUND")} | " +
                $"CharacterController: {(controller != null ? controller.name : "NOT FOUND")} | " +
                $"ThisCollider: {(_triggerVolume != null ? _triggerVolume.name : "NULL")} " +
                $"(isTrigger: {(_triggerVolume != null && _triggerVolume.isTrigger)})",
                this);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!_showDebugLogs || !_logTriggerStay)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            UnityEngine.Debug.Log(
                $"[{nameof(PlayersTeleportTrigger)}] OnTriggerStay | " +
                $"Other: {GetHierarchyPath(other.transform)} | " +
                $"Avatar: {(avatar != null ? GetHierarchyPath(avatar.transform) : "NOT FOUND")}",
                this);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!_showDebugLogs)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            UnityEngine.Debug.Log(
                $"[{nameof(PlayersTeleportTrigger)}] OnTriggerExit | " +
                $"Other: {GetHierarchyPath(other.transform)} | " +
                $"Avatar: {(avatar != null ? GetHierarchyPath(avatar.transform) : "NOT FOUND")}",
                this);
        }

        private static string GetHierarchyPath(Transform target)
        {
            if (target == null)
                return "NULL";

            string path = target.name;
            while (target.parent != null)
            {
                target = target.parent;
                path = target.name + "/" + path;
            }

            return path;
        }

        private void Update()
        {
            if (_teleportInProgress || (_triggerOnce && _hasTriggered))
                return;

            if (Time.unscaledTime < _nextDetectionTime)
                return;

            _nextDetectionTime = Time.unscaledTime + _detectionRefreshInterval;
            RefreshPlayers();

            // playersToTeleport is populated only when the coroutine starts.
            // Testing it here prevented the trigger from ever starting.
            if (_activePlayers.Count == 0)
            {
                if (_showDebugLogs)
                    UnityEngine.Debug.Log($"[{nameof(PlayersTeleportTrigger)}] Detection skipped: no active Avatar found.", this);
                return;
            }

            bool conditionMet = _detectionMode == DetectionMode.FirstPlayerEnters
                ? IsAnyPlayerInside()
                : AreAllPlayersInside();

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(PlayersTeleportTrigger)}] Detection check | " +
                    $"Mode: {_detectionMode} | Active Avatars: {_activePlayers.Count} | " +
                    $"Condition met: {conditionMet}",
                    this);
            }

            if (!conditionMet)
                return;

            if (!ValidateConfiguration())
                return;

            _hasTriggered = true;
            StartCoroutine(TeleportRoutine());
        }

        private void RefreshPlayers()
        {
            _activePlayers.Clear();
            _uniquePlayers.Clear();

            // PlayerManager remains the preferred source, but it is not required
            // for trigger detection. A missing or not-yet-populated manager used
            // to make the trigger silently ignore every player.
            if (_playerManager != null)
                _playerManager.GetActivePlayers(_activePlayers);

            // Fallback: discover active Avatars directly in the scene. This also
            // covers the short initialization window before PlayerManager has
            // registered players.
            if (_activePlayers.Count == 0)
            {
                Avatar[] sceneAvatars = FindObjectsByType<Avatar>();
                for (int i = 0; i < sceneAvatars.Length; i++)
                    if (sceneAvatars[i] && sceneAvatars[i].isActiveAndEnabled && sceneAvatars[i].gameObject.activeInHierarchy) _activePlayers.Add(sceneAvatars[i]);
            }

            for (int i = _activePlayers.Count - 1; i >= 0; i--)
            {
                Avatar avatar = _activePlayers[i];
                if (!avatar || !avatar.isActiveAndEnabled || !avatar.gameObject.activeInHierarchy || !_uniquePlayers.Add(avatar)) _activePlayers.RemoveAt(i);
            }
        }

        private bool IsAnyPlayerInside()
        {
            for (int i = 0; i < _activePlayers.Count; i++)
                if (IsPlayerInside(_activePlayers[i]))
                    return true;

            return false;
        }

        private bool AreAllPlayersInside()
        {
            if (_activePlayers.Count == 0)
                return false;

            for (int i = 0; i < _activePlayers.Count; i++)
                if (!IsPlayerInside(_activePlayers[i]))
                    return false;

            return true;
        }

        private bool IsPlayerInside(Avatar avatar)
        {
            if (!avatar || !_triggerVolume || !_triggerVolume.enabled || !_triggerVolume.gameObject.activeInHierarchy)
                return false;

            // Avatar owns a CharacterController on its root. Test it directly:
            // child hurtboxes are often triggers and ComputePenetration is not
            // reliable for every trigger/controller collider combination.
            CharacterController characterController = avatar.GetComponent<CharacterController>();
            if (characterController && characterController.enabled && characterController.gameObject.activeInHierarchy)
            {
                Bounds playerBounds = characterController.bounds;
                playerBounds.Expand(_boundsTolerance * 2f);
                return _triggerVolume.bounds.Intersects(playerBounds);
            }

            // Fallback for player prefabs that do not use a root CharacterController.
            Collider[] colliders = avatar.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider playerCollider = colliders[i];
                if (!playerCollider || !playerCollider.enabled || !playerCollider.gameObject.activeInHierarchy || playerCollider.isTrigger)
                    continue;

                Bounds playerBounds = playerCollider.bounds;
                playerBounds.Expand(_boundsTolerance * 2f);
                if (_triggerVolume.bounds.Intersects(playerBounds))
                    return true;
            }

            return false;
        }

        private bool ValidateConfiguration()
        {
            if (!_triggerVolume || !_screenFade || !_destination)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(PlayersTeleportTrigger)}] {name}: Trigger, Screen Fade and Destination are required. " +
                    $"Trigger: {_triggerVolume}, ScreenFade: {_screenFade}, Destination: {_destination}.",
                    this);
                return false;
            }

            if (!_destinationMovementSpace)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(PlayersTeleportTrigger)}] {name}: no destination MovementSpace assigned or found on Destination.",
                    this);
                return false;
            }

            if (_requireAllPlayersToBeValid)
            {
                for (int i = 0; i < _activePlayers.Count; i++)
                {
                    if (!_activePlayers[i] || !_activePlayers[i].GetComponent<CharacterController>())
                    {
                        UnityEngine.Debug.LogError(
                            $"[{nameof(PlayersTeleportTrigger)}] {name}: Avatar at index {i} has no root CharacterController.",
                            this);
                        return false;
                    }
                }
            }

            return true;
        }

        private IEnumerator TeleportRoutine()
        {
            _teleportInProgress = true;
            _playersToTeleport.Clear();

            // Freeze the exact active-player set for this transition.
            for (int i = 0; i < _activePlayers.Count; i++)
                if (_activePlayers[i])
                    _playersToTeleport.Add(_activePlayers[i]);

            yield return Fade(1f, _fadeOutDuration);

            if (_blackScreenDuration > 0f)
                yield return Wait(_blackScreenDuration);

            for (int i = 0; i < _playersToTeleport.Count; i++)
            {
                Avatar avatar = _playersToTeleport[i];
                if (!avatar)
                    continue;

                Transform target = GetDestinationForPlayer(i);
                if (!target)
                    continue;

                CharacterController controller = avatar.GetComponent<CharacterController>();
                bool controllerWasEnabled = controller && controller.enabled;

                if (controllerWasEnabled)
                    controller.enabled = false;

                avatar.transform.SetPositionAndRotation(target.position, target.rotation);
                avatar.HorizontalVelocity = Vector3.zero;

                // Explicitly clear the previous registration, including any
                // in-progress blend owned by that MovementSpace. This also handles
                // teleporting to another point inside the same MovementSpace.
                MovementSpace previousMovementSpace = avatar.CurrentMovementSpace;
                if (previousMovementSpace)
                    previousMovementSpace.UnregisterPlayer(avatar.gameObject);

                // Re-register through Avatar's normal ownership API.
                avatar.SetMovementSpace(_destinationMovementSpace);
                avatar.SetMovementSpaceRotation(_destinationMovementSpace.transform.rotation);

                if (_showDebugLogs)
                {
                    UnityEngine.Debug.Log(
                        $"[{nameof(PlayersTeleportTrigger)}] Avatar teleported | " +
                        $"Avatar: {avatar.name} | " +
                        $"MovementSpace: {_destinationMovementSpace.name} | " +
                        $"Avatar rotation: {avatar.transform.eulerAngles} | " +
                        $"MovementSpace rotation: {_destinationMovementSpace.transform.eulerAngles} | " +
                        $"Angle difference: {Quaternion.Angle(avatar.transform.rotation, _destinationMovementSpace.transform.rotation):F2}°",
                        avatar);
                }

                if (controllerWasEnabled)
                    controller.enabled = true;
            }

            // Let the teleported transforms and CharacterControllers settle before
            // asking the camera rig to rebuild its player projection/blend state.
            yield return null;

            if (_cameraSetup)
            {
                _cameraSetup.NotifyPlayersTeleported();

                if (_showDebugLogs)
                    UnityEngine.Debug.Log(
                        $"[{nameof(PlayersTeleportTrigger)}] Camera notified after teleport. " +
                        $"Target MovementSpace rotation: {_destinationMovementSpace.transform.eulerAngles}",
                        _cameraSetup);
            }
            else if (_showDebugLogs)
            {
                UnityEngine.Debug.LogWarning(
                    $"[{nameof(PlayersTeleportTrigger)}] Camera Setup reference is missing; camera was not notified.",
                    this);
            }

            yield return Fade(0f, _fadeInDuration);

            if (_showDebugLogs)
                UnityEngine.Debug.Log($"[{nameof(PlayersTeleportTrigger)}] Teleported {_playersToTeleport.Count} Avatar(s) to {_destination.name}.", this);

            _teleportInProgress = false;
        }

        private Transform GetDestinationForPlayer(int playerIndex)
        {
            if (_destinationPoints != null && playerIndex < _destinationPoints.Length && _destinationPoints[playerIndex])
                return _destinationPoints[playerIndex];

            return _destination;
        }

        private IEnumerator Fade(float targetAlpha, float duration)
        {
            if (!_screenFade)
                yield break;

            float startAlpha = _screenFade.alpha;
            if (duration <= 0f)
            {
                _screenFade.alpha = targetAlpha;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                _screenFade.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            _screenFade.alpha = targetAlpha;
        }

        private IEnumerator Wait(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
        }

        private void OnValidate()
        {
            _detectionRefreshInterval = Mathf.Max(0.02f, _detectionRefreshInterval);
            _boundsTolerance = Mathf.Max(0f, _boundsTolerance);
            _fadeOutDuration = Mathf.Max(0f, _fadeOutDuration);
            _blackScreenDuration = Mathf.Max(0f, _blackScreenDuration);
            _fadeInDuration = Mathf.Max(0f, _fadeInDuration);
        }

        private void OnDrawGizmosSelected()
        {
            Collider volume = _triggerVolume != null ? _triggerVolume : GetComponent<Collider>();
            if (volume == null)
                return;

            Gizmos.color = new Color(0.1f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);

            if (_destination != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position, _destination.position);
                Gizmos.DrawWireSphere(_destination.position, 0.2f);
            }

            if (_destinationPoints == null)
                return;

            Gizmos.color = Color.yellow;
            for (int i = 0; i < _destinationPoints.Length; i++)
                if (_destinationPoints[i] != null)
                    Gizmos.DrawWireSphere(_destinationPoints[i].position, 0.15f);
        }
    }
}
