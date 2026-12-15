using System.Collections;
using System.Collections.Generic;
using _Old.Gameplay;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
using UnityEngine;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace _Dev.Vincent.LD_Wips.Lvl01
{
    /// <summary>
    /// Displays a Canvas with a fade-in when the configured player detection condition is met.
    /// This trigger does not move, rotate, disable or otherwise modify any Avatar.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class PlayersCanvasTrigger : MonoBehaviour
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
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Detection")]
        [SerializeField] private DetectionMode detectionMode = DetectionMode.FirstPlayerEnters;
        [SerializeField, Min(0.02f)] private float detectionRefreshInterval = 0.05f;
        [SerializeField, Min(0f)] private float boundsTolerance = 0.02f;

        [Header("Fade In")]
        [SerializeField, Min(0f)] private float fadeInDuration = 0.5f;

        [Header("Behaviour")]
        [SerializeField] private bool hideCanvasOnAwake = true;
        [SerializeField] private bool triggerOnce = true;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = true;

        private readonly List<Avatar> activePlayers = new();
        private readonly HashSet<Avatar> uniquePlayers = new();

        private float nextDetectionTime;
        private bool hasTriggered;
        private bool isFading;
        private Coroutine fadeCoroutine;

        private void Awake()
        {
            if (triggerVolume == null)
                triggerVolume = GetComponent<Collider>();

            if (triggerVolume != null)
                triggerVolume.isTrigger = true;

            if (targetCanvas != null)
            {
                if (canvasGroup == null)
                    canvasGroup = targetCanvas.GetComponent<CanvasGroup>();

                if (canvasGroup == null)
                    canvasGroup = targetCanvas.gameObject.AddComponent<CanvasGroup>();

                if (hideCanvasOnAwake)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = false;
                    targetCanvas.gameObject.SetActive(false);
                }
            }

            if (triggerVolume == null)
                Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: no Collider found.", this);

            if (targetCanvas == null)
                Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: no Canvas assigned.", this);
        }

        private void OnEnable()
        {
            nextDetectionTime = 0f;
        }

        private void Update()
        {
            if (hasTriggered && triggerOnce)
                return;

            if (Time.unscaledTime < nextDetectionTime)
                return;

            nextDetectionTime = Time.unscaledTime + detectionRefreshInterval;
            RefreshPlayers();

            if (activePlayers.Count == 0)
                return;

            bool conditionMet = detectionMode == DetectionMode.FirstPlayerEnters
                ? IsAnyPlayerInside()
                : AreAllPlayersInside();

            if (!conditionMet)
                return;

            ShowCanvas();
        }

        private void RefreshPlayers()
        {
            activePlayers.Clear();
            uniquePlayers.Clear();

            if (playerManager != null)
                playerManager.GetActivePlayers(activePlayers);

            // Fallback while PlayerManager is not assigned or has not registered players yet.
            if (activePlayers.Count == 0)
            {
                Avatar[] sceneAvatars = FindObjectsByType<Avatar>(FindObjectsSortMode.None);
                for (int i = 0; i < sceneAvatars.Length; i++)
                {
                    Avatar avatar = sceneAvatars[i];
                    if (avatar != null &&
                        avatar.isActiveAndEnabled &&
                        avatar.gameObject.activeInHierarchy)
                    {
                        activePlayers.Add(avatar);
                    }
                }
            }

            for (int i = activePlayers.Count - 1; i >= 0; i--)
            {
                Avatar avatar = activePlayers[i];
                if (avatar == null ||
                    !avatar.isActiveAndEnabled ||
                    !avatar.gameObject.activeInHierarchy ||
                    !uniquePlayers.Add(avatar))
                {
                    activePlayers.RemoveAt(i);
                }
            }
        }

        private bool IsAnyPlayerInside()
        {
            for (int i = 0; i < activePlayers.Count; i++)
            {
                if (IsPlayerInside(activePlayers[i]))
                    return true;
            }

            return false;
        }

        private bool AreAllPlayersInside()
        {
            if (activePlayers.Count == 0)
                return false;

            for (int i = 0; i < activePlayers.Count; i++)
            {
                if (!IsPlayerInside(activePlayers[i]))
                    return false;
            }

            return true;
        }

        private bool IsPlayerInside(Avatar avatar)
        {
            if (avatar == null ||
                triggerVolume == null ||
                !triggerVolume.enabled ||
                !triggerVolume.gameObject.activeInHierarchy)
            {
                return false;
            }

            CharacterController characterController = avatar.GetComponent<CharacterController>();
            if (characterController != null &&
                characterController.enabled &&
                characterController.gameObject.activeInHierarchy)
            {
                Bounds playerBounds = characterController.bounds;
                playerBounds.Expand(boundsTolerance * 2f);
                return triggerVolume.bounds.Intersects(playerBounds);
            }

            // Fallback for Avatars without a root CharacterController.
            Collider[] colliders = avatar.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider playerCollider = colliders[i];
                if (playerCollider == null ||
                    !playerCollider.enabled ||
                    !playerCollider.gameObject.activeInHierarchy ||
                    playerCollider.isTrigger)
                {
                    continue;
                }

                Bounds playerBounds = playerCollider.bounds;
                playerBounds.Expand(boundsTolerance * 2f);
                if (triggerVolume.bounds.Intersects(playerBounds))
                    return true;
            }

            return false;
        }

        private void ShowCanvas()
        {
            if (targetCanvas == null)
            {
                Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: cannot display Canvas because no Canvas is assigned.", this);
                return;
            }

            if (isFading || (canvasGroup != null && canvasGroup.alpha >= 1f))
                return;

            targetCanvas.gameObject.SetActive(true);
            targetCanvas.enabled = true;

            if (canvasGroup == null)
            {
                canvasGroup = targetCanvas.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                    canvasGroup = targetCanvas.gameObject.AddComponent<CanvasGroup>();
            }

            hasTriggered = true;

            if (fadeCoroutine != null)
                StopCoroutine(fadeCoroutine);

            fadeCoroutine = StartCoroutine(FadeCanvasIn());

            if (showDebugLogs)
            {
                Debug.Log(
                    $"[{nameof(PlayersCanvasTrigger)}] Canvas fade-in started: {targetCanvas.name}. " +
                    $"Duration: {fadeInDuration:0.##}s. Detection mode: {detectionMode}.",
                    this);
            }
        }

        private IEnumerator FadeCanvasIn()
        {
            isFading = true;

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            if (fadeInDuration <= 0f)
            {
                canvasGroup.alpha = 1f;
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < fadeInDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    canvasGroup.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
                    yield return null;
                }

                canvasGroup.alpha = 1f;
            }

            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            isFading = false;
            fadeCoroutine = null;
        }

        private void OnDisable()
        {
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            isFading = false;
        }

        private void OnValidate()
        {
            detectionRefreshInterval = Mathf.Max(0.02f, detectionRefreshInterval);
            boundsTolerance = Mathf.Max(0f, boundsTolerance);
            fadeInDuration = Mathf.Max(0f, fadeInDuration);
        }

        private void OnDrawGizmosSelected()
        {
            Collider volume = triggerVolume != null ? triggerVolume : GetComponent<Collider>();
            if (volume == null)
                return;

            Gizmos.color = new Color(0.1f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);
        }
    }
}