using System.Collections;
using System.Collections.Generic;
using _Old.Gameplay;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
using _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem;
using UnityEngine;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace _Dev.Vincent.LD_Wips.Lvl01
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

        [Header("References")]
        [SerializeField] private PlayerManager playerManager;
        [SerializeField] private Collider triggerVolume;
        [SerializeField] private CanvasGroup screenFade;
        [SerializeField] private VCameraSetupFollow cameraSetup;

        [Header("Detection")]
        [SerializeField] private DetectionMode detectionMode = DetectionMode.AllPlayersInside;
        [SerializeField, Min(0.02f)] private float detectionRefreshInterval = 0.05f;
        [SerializeField, Min(0f)] private float boundsTolerance = 0.02f;

        [Header("Destination")]
        [Tooltip("Fallback destination used when no per-player destination point is assigned.")]
        [SerializeField] private Transform destination;
        [Tooltip("Optional destination points, in PlayerManager order. Missing entries use Destination.")]
        [SerializeField] private Transform[] destinationPoints;
        [Tooltip("MovementSpace assigned to every teleported Avatar. If empty, it is searched on Destination or its parents.")]
        [SerializeField] private MovementSpace destinationMovementSpace;

        [Header("Screen Fade")]
        [SerializeField, Min(0f)] private float fadeOutDuration = 0.35f;
        [SerializeField, Min(0f)] private float blackScreenDuration = 0.15f;
        [SerializeField, Min(0f)] private float fadeInDuration = 0.35f;
        [SerializeField] private bool useUnscaledTime = true;

        [Header("Behaviour")]
        [SerializeField] private bool triggerOnce = true;
        [SerializeField] private bool requireAllPlayersToBeValid = true;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = true;

        private readonly List<Avatar> activePlayers = new();
        private readonly List<Avatar> playersToTeleport = new();
        private readonly HashSet<Avatar> uniquePlayers = new();

        private float nextDetectionTime;
        private bool hasTriggered;
        private bool teleportInProgress;

        private void Awake()
        {
            if (triggerVolume == null)
                triggerVolume = GetComponent<Collider>();

            if (triggerVolume != null)
                triggerVolume.isTrigger = true;

            if (destinationMovementSpace == null && destination != null)
            {
                destinationMovementSpace = destination.GetComponent<MovementSpace>();
                if (destinationMovementSpace == null)
                    destinationMovementSpace = destination.GetComponentInParent<MovementSpace>();
            }

            if (screenFade != null)
                screenFade.alpha = 0f;

            if (triggerVolume == null)
                Debug.LogError($"[{nameof(PlayersTeleportTrigger)}] {name}: no Collider found.", this);
            else if (!triggerVolume.isTrigger)
                Debug.LogWarning($"[{nameof(PlayersTeleportTrigger)}] {name}: Collider was not a trigger; enabling isTrigger.", this);
        }

        private void OnEnable()
        {
            nextDetectionTime = 0f;
        }

        [Header("Trigger Callback Debug")]
        [SerializeField] private bool logTriggerStay;
        
        private void OnTriggerEnter(Collider other)
        {
            if (!showDebugLogs)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            CharacterController controller = other.GetComponentInParent<CharacterController>();

            Debug.Log(
                $"[{nameof(PlayersTeleportTrigger)}] OnTriggerEnter | " +
                $"Other: {GetHierarchyPath(other.transform)} | " +
                $"Avatar: {(avatar != null ? GetHierarchyPath(avatar.transform) : "NOT FOUND")} | " +
                $"CharacterController: {(controller != null ? controller.name : "NOT FOUND")} | " +
                $"ThisCollider: {(triggerVolume != null ? triggerVolume.name : "NULL")} " +
                $"(isTrigger: {(triggerVolume != null && triggerVolume.isTrigger)})",
                this);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!showDebugLogs || !logTriggerStay)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            Debug.Log(
                $"[{nameof(PlayersTeleportTrigger)}] OnTriggerStay | " +
                $"Other: {GetHierarchyPath(other.transform)} | " +
                $"Avatar: {(avatar != null ? GetHierarchyPath(avatar.transform) : "NOT FOUND")}",
                this);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!showDebugLogs)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            Debug.Log(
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
            if (teleportInProgress || (triggerOnce && hasTriggered))
                return;

            if (Time.unscaledTime < nextDetectionTime)
                return;

            nextDetectionTime = Time.unscaledTime + detectionRefreshInterval;
            RefreshPlayers();

            // playersToTeleport is populated only when the coroutine starts.
            // Testing it here prevented the trigger from ever starting.
            if (activePlayers.Count == 0)
            {
                if (showDebugLogs)
                    Debug.Log($"[{nameof(PlayersTeleportTrigger)}] Detection skipped: no active Avatar found.", this);
                return;
            }

            bool conditionMet = detectionMode == DetectionMode.FirstPlayerEnters
                ? IsAnyPlayerInside()
                : AreAllPlayersInside();

            if (showDebugLogs)
            {
                Debug.Log(
                    $"[{nameof(PlayersTeleportTrigger)}] Detection check | " +
                    $"Mode: {detectionMode} | Active Avatars: {activePlayers.Count} | " +
                    $"Condition met: {conditionMet}",
                    this);
            }

            if (!conditionMet)
                return;

            if (!ValidateConfiguration())
                return;

            hasTriggered = true;
            StartCoroutine(TeleportRoutine());
        }

        private void RefreshPlayers()
        {
            activePlayers.Clear();
            uniquePlayers.Clear();

            // PlayerManager remains the preferred source, but it is not required
            // for trigger detection. A missing or not-yet-populated manager used
            // to make the trigger silently ignore every player.
            if (playerManager != null)
                playerManager.GetActivePlayers(activePlayers);

            // Fallback: discover active Avatars directly in the scene. This also
            // covers the short initialization window before PlayerManager has
            // registered players.
            if (activePlayers.Count == 0)
            {
                Avatar[] sceneAvatars = FindObjectsByType<Avatar>(FindObjectsSortMode.None);
                for (int i = 0; i < sceneAvatars.Length; i++)
                    if (sceneAvatars[i] != null && sceneAvatars[i].isActiveAndEnabled &&
                        sceneAvatars[i].gameObject.activeInHierarchy)
                        activePlayers.Add(sceneAvatars[i]);
            }

            for (int i = activePlayers.Count - 1; i >= 0; i--)
            {
                Avatar avatar = activePlayers[i];
                if (avatar == null ||
                    !avatar.isActiveAndEnabled ||
                    !avatar.gameObject.activeInHierarchy ||
                    !uniquePlayers.Add(avatar))
                    activePlayers.RemoveAt(i);
            }
        }

        private bool IsAnyPlayerInside()
        {
            for (int i = 0; i < activePlayers.Count; i++)
                if (IsPlayerInside(activePlayers[i]))
                    return true;

            return false;
        }

        private bool AreAllPlayersInside()
        {
            if (activePlayers.Count == 0)
                return false;

            for (int i = 0; i < activePlayers.Count; i++)
                if (!IsPlayerInside(activePlayers[i]))
                    return false;

            return true;
        }

        private bool IsPlayerInside(Avatar avatar)
        {
            if (avatar == null || triggerVolume == null ||
                !triggerVolume.enabled || !triggerVolume.gameObject.activeInHierarchy)
                return false;

            // Avatar owns a CharacterController on its root. Test it directly:
            // child hurtboxes are often triggers and ComputePenetration is not
            // reliable for every trigger/controller collider combination.
            CharacterController characterController = avatar.GetComponent<CharacterController>();
            if (characterController != null &&
                characterController.enabled &&
                characterController.gameObject.activeInHierarchy)
            {
                Bounds playerBounds = characterController.bounds;
                playerBounds.Expand(boundsTolerance * 2f);
                return triggerVolume.bounds.Intersects(playerBounds);
            }

            // Fallback for player prefabs that do not use a root CharacterController.
            Collider[] colliders = avatar.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider playerCollider = colliders[i];
                if (playerCollider == null ||
                    !playerCollider.enabled ||
                    !playerCollider.gameObject.activeInHierarchy ||
                    playerCollider.isTrigger)
                    continue;

                Bounds playerBounds = playerCollider.bounds;
                playerBounds.Expand(boundsTolerance * 2f);
                if (triggerVolume.bounds.Intersects(playerBounds))
                    return true;
            }

            return false;
        }

        private bool ValidateConfiguration()
        {
            if (triggerVolume == null || screenFade == null || destination == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayersTeleportTrigger)}] {name}: Trigger, Screen Fade and Destination are required. " +
                    $"Trigger: {triggerVolume != null}, ScreenFade: {screenFade != null}, Destination: {destination != null}.",
                    this);
                return false;
            }

            if (destinationMovementSpace == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayersTeleportTrigger)}] {name}: no destination MovementSpace assigned or found on Destination.",
                    this);
                return false;
            }

            if (requireAllPlayersToBeValid)
            {
                for (int i = 0; i < activePlayers.Count; i++)
                {
                    if (activePlayers[i] == null ||
                        activePlayers[i].GetComponent<CharacterController>() == null)
                    {
                        Debug.LogError(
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
            teleportInProgress = true;
            playersToTeleport.Clear();

            // Freeze the exact active-player set for this transition.
            for (int i = 0; i < activePlayers.Count; i++)
                if (activePlayers[i] != null)
                    playersToTeleport.Add(activePlayers[i]);

            yield return Fade(1f, fadeOutDuration);

            if (blackScreenDuration > 0f)
                yield return Wait(blackScreenDuration);

            for (int i = 0; i < playersToTeleport.Count; i++)
            {
                Avatar avatar = playersToTeleport[i];
                if (avatar == null)
                    continue;

                Transform target = GetDestinationForPlayer(i);
                if (target == null)
                    continue;

                CharacterController controller = avatar.GetComponent<CharacterController>();
                bool controllerWasEnabled = controller != null && controller.enabled;

                if (controllerWasEnabled)
                    controller.enabled = false;

                avatar.transform.SetPositionAndRotation(target.position, target.rotation);
                avatar.HorizontalVelocity = Vector3.zero;

                // Explicitly clear the previous registration, including any
                // in-progress blend owned by that MovementSpace. This also handles
                // teleporting to another point inside the same MovementSpace.
                MovementSpace previousMovementSpace = avatar.CurrentMovementSpace;
                if (previousMovementSpace != null)
                    previousMovementSpace.UnregisterPlayer(avatar.gameObject);

                // Re-register through Avatar's normal ownership API.
                avatar.SetMovementSpace(destinationMovementSpace);
                avatar.SetMovementSpaceRotation(destinationMovementSpace.transform.rotation);

                if (showDebugLogs)
                {
                    Debug.Log(
                        $"[{nameof(PlayersTeleportTrigger)}] Avatar teleported | " +
                        $"Avatar: {avatar.name} | " +
                        $"MovementSpace: {destinationMovementSpace.name} | " +
                        $"Avatar rotation: {avatar.transform.eulerAngles} | " +
                        $"MovementSpace rotation: {destinationMovementSpace.transform.eulerAngles} | " +
                        $"Angle difference: {Quaternion.Angle(avatar.transform.rotation, destinationMovementSpace.transform.rotation):F2}°",
                        avatar);
                }

                if (controllerWasEnabled)
                    controller.enabled = true;
            }

            // Let the teleported transforms and CharacterControllers settle before
            // asking the camera rig to rebuild its player projection/blend state.
            yield return null;

            if (cameraSetup != null)
            {
                cameraSetup.NotifyPlayersTeleported();

                if (showDebugLogs)
                    Debug.Log(
                        $"[{nameof(PlayersTeleportTrigger)}] Camera notified after teleport. " +
                        $"Target MovementSpace rotation: {destinationMovementSpace.transform.eulerAngles}",
                        cameraSetup);
            }
            else if (showDebugLogs)
            {
                Debug.LogWarning(
                    $"[{nameof(PlayersTeleportTrigger)}] Camera Setup reference is missing; camera was not notified.",
                    this);
            }

            yield return Fade(0f, fadeInDuration);

            if (showDebugLogs)
                Debug.Log($"[{nameof(PlayersTeleportTrigger)}] Teleported {playersToTeleport.Count} Avatar(s) to {destination.name}.", this);

            teleportInProgress = false;
        }

        private Transform GetDestinationForPlayer(int playerIndex)
        {
            if (destinationPoints != null &&
                playerIndex < destinationPoints.Length &&
                destinationPoints[playerIndex] != null)
                return destinationPoints[playerIndex];

            return destination;
        }

        private IEnumerator Fade(float targetAlpha, float duration)
        {
            if (screenFade == null)
                yield break;

            float startAlpha = screenFade.alpha;
            if (duration <= 0f)
            {
                screenFade.alpha = targetAlpha;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                screenFade.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            screenFade.alpha = targetAlpha;
        }

        private IEnumerator Wait(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
        }

        private void OnValidate()
        {
            detectionRefreshInterval = Mathf.Max(0.02f, detectionRefreshInterval);
            boundsTolerance = Mathf.Max(0f, boundsTolerance);
            fadeOutDuration = Mathf.Max(0f, fadeOutDuration);
            blackScreenDuration = Mathf.Max(0f, blackScreenDuration);
            fadeInDuration = Mathf.Max(0f, fadeInDuration);
        }

        private void OnDrawGizmosSelected()
        {
            Collider volume = triggerVolume != null ? triggerVolume : GetComponent<Collider>();
            if (volume == null)
                return;

            Gizmos.color = new Color(0.1f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);

            if (destination != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position, destination.position);
                Gizmos.DrawWireSphere(destination.position, 0.2f);
            }

            if (destinationPoints == null)
                return;

            Gizmos.color = Color.yellow;
            for (int i = 0; i < destinationPoints.Length; i++)
                if (destinationPoints[i] != null)
                    Gizmos.DrawWireSphere(destinationPoints[i].position, 0.15f);
        }
    }
}