using System.Collections;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Managers;
using UnityEngine;
using UnityEngine.Serialization;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement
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

        [Header("References")] private PlayerManager _playerManager;
        [FormerlySerializedAs("triggerVolume")] [SerializeField] private Collider _triggerVolume;
        [FormerlySerializedAs("targetCanvas")] [SerializeField] private Canvas _targetCanvas;
        [FormerlySerializedAs("canvasGroup")] [SerializeField] private CanvasGroup _canvasGroup;

        [FormerlySerializedAs("detectionMode")]
        [Header("Detection")]
        [SerializeField] private DetectionMode _detectionMode = DetectionMode.FirstPlayerEnters;
        [FormerlySerializedAs("detectionRefreshInterval")] [SerializeField, Min(0.02f)] private float _detectionRefreshInterval = 0.05f;
        [FormerlySerializedAs("boundsTolerance")] [SerializeField, Min(0f)] private float _boundsTolerance = 0.02f;

        [FormerlySerializedAs("fadeInDuration")]
        [Header("Fade In")]
        [SerializeField, Min(0f)] private float _fadeInDuration = 0.5f;

        [FormerlySerializedAs("hideCanvasOnAwake")]
        [Header("Behaviour")]
        [SerializeField] private bool _hideCanvasOnAwake = true;
        [FormerlySerializedAs("triggerOnce")] [SerializeField] private bool _triggerOnce = true;

        [FormerlySerializedAs("showDebugLogs")]
        [Header("Debug")]
        [SerializeField] private bool _showDebugLogs = true;

        private readonly List<Avatar> _activePlayers = new();
        private readonly HashSet<Avatar> _uniquePlayers = new();

        private float _nextDetectionTime;
        private bool _hasTriggered;
        private bool _isFading;
        private Coroutine _fadeCoroutine;

        private void Awake()
        {
            if (!_triggerVolume)
                _triggerVolume = GetComponent<Collider>();

            if (_triggerVolume)
                _triggerVolume.isTrigger = true;

            if (_targetCanvas)
            {
                if (!_canvasGroup)
                    _canvasGroup = _targetCanvas.GetComponent<CanvasGroup>();

                if (!_canvasGroup)
                    _canvasGroup = _targetCanvas.gameObject.AddComponent<CanvasGroup>();

                if (_hideCanvasOnAwake)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.interactable = false;
                    _canvasGroup.blocksRaycasts = false;
                    _targetCanvas.gameObject.SetActive(false);
                }
            }

            if (!_triggerVolume)
                UnityEngine.Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: no Collider found.", this);

            if (!_targetCanvas)
                UnityEngine.Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: no Canvas assigned.", this);
        }

        private void OnEnable()
        {
            _nextDetectionTime = 0f;
        }

        private void Update()
        {
            if (_hasTriggered && _triggerOnce)
                return;

            if (Time.unscaledTime < _nextDetectionTime)
                return;

            _nextDetectionTime = Time.unscaledTime + _detectionRefreshInterval;
            RefreshPlayers();

            if (_activePlayers.Count == 0)
                return;

            bool conditionMet = _detectionMode == DetectionMode.FirstPlayerEnters
                ? IsAnyPlayerInside()
                : AreAllPlayersInside();

            if (!conditionMet)
                return;

            ShowCanvas();
        }

        private void RefreshPlayers()
        {
            _activePlayers.Clear();
            _uniquePlayers.Clear();

            if (_playerManager)
                _playerManager.GetActivePlayers(_activePlayers);

            // Fallback while PlayerManager is not assigned or has not registered players yet.
            if (_activePlayers.Count == 0)
            {
                Avatar[] sceneAvatars = FindObjectsByType<Avatar>();
                for (int i = 0; i < sceneAvatars.Length; i++)
                {
                    Avatar avatar = sceneAvatars[i];
                    if (avatar && avatar.isActiveAndEnabled && avatar.gameObject.activeInHierarchy)
                    {
                        _activePlayers.Add(avatar);
                    }
                }
            }

            for (int i = _activePlayers.Count - 1; i >= 0; i--)
            {
                Avatar avatar = _activePlayers[i];
                if (!avatar || !avatar.isActiveAndEnabled || !avatar.gameObject.activeInHierarchy || !_uniquePlayers.Add(avatar))
                {
                    _activePlayers.RemoveAt(i);
                }
            }
        }

        private bool IsAnyPlayerInside()
        {
            for (int i = 0; i < _activePlayers.Count; i++)
            {
                if (IsPlayerInside(_activePlayers[i]))
                    return true;
            }

            return false;
        }

        private bool AreAllPlayersInside()
        {
            if (_activePlayers.Count == 0)
                return false;

            for (int i = 0; i < _activePlayers.Count; i++)
            {
                if (!IsPlayerInside(_activePlayers[i]))
                    return false;
            }

            return true;
        }

        private bool IsPlayerInside(Avatar avatar)
        {
            if (!avatar ||
                !_triggerVolume ||
                !_triggerVolume.enabled ||
                !_triggerVolume.gameObject.activeInHierarchy)
            {
                return false;
            }

            CharacterController characterController = avatar.GetComponent<CharacterController>();
            if (characterController &&
                characterController.enabled &&
                characterController.gameObject.activeInHierarchy)
            {
                Bounds playerBounds = characterController.bounds;
                playerBounds.Expand(_boundsTolerance * 2f);
                return _triggerVolume.bounds.Intersects(playerBounds);
            }

            // Fallback for Avatars without a root CharacterController.
            Collider[] colliders = avatar.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider playerCollider = colliders[i];
                if (!playerCollider ||
                    !playerCollider.enabled ||
                    !playerCollider.gameObject.activeInHierarchy ||
                    playerCollider.isTrigger)
                {
                    continue;
                }

                Bounds playerBounds = playerCollider.bounds;
                playerBounds.Expand(_boundsTolerance * 2f);
                if (_triggerVolume.bounds.Intersects(playerBounds))
                    return true;
            }

            return false;
        }

        private void ShowCanvas()
        {
            if (!_targetCanvas)
            {
                UnityEngine.Debug.LogError($"[{nameof(PlayersCanvasTrigger)}] {name}: cannot display Canvas because no Canvas is assigned.", this);
                return;
            }

            if (_isFading || (_canvasGroup && _canvasGroup.alpha >= 1f))
                return;

            _targetCanvas.gameObject.SetActive(true);
            _targetCanvas.enabled = true;

            if (!_canvasGroup)
            {
                _canvasGroup = _targetCanvas.GetComponent<CanvasGroup>();
                if (!_canvasGroup)
                    _canvasGroup = _targetCanvas.gameObject.AddComponent<CanvasGroup>();
            }

            _hasTriggered = true;

            if (_fadeCoroutine != null)
                StopCoroutine(_fadeCoroutine);

            _fadeCoroutine = StartCoroutine(FadeCanvasIn());

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(PlayersCanvasTrigger)}] Canvas fade-in started: {_targetCanvas.name}. " +
                    $"Duration: {_fadeInDuration:0.##}s. Detection mode: {_detectionMode}.",
                    this);
            }
        }

        private IEnumerator FadeCanvasIn()
        {
            _isFading = true;

            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            if (_fadeInDuration <= 0f)
            {
                _canvasGroup.alpha = 1f;
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < _fadeInDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    _canvasGroup.alpha = Mathf.Clamp01(elapsed / _fadeInDuration);
                    yield return null;
                }

                _canvasGroup.alpha = 1f;
            }

            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;

            _isFading = false;
            _fadeCoroutine = null;
        }

        private void OnDisable()
        {
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }

            _isFading = false;
        }

        private void OnValidate()
        {
            _detectionRefreshInterval = Mathf.Max(0.02f, _detectionRefreshInterval);
            _boundsTolerance = Mathf.Max(0f, _boundsTolerance);
            _fadeInDuration = Mathf.Max(0f, _fadeInDuration);
        }

        private void OnDrawGizmosSelected()
        {
            Collider volume = _triggerVolume ? _triggerVolume : GetComponent<Collider>();
            if (!volume)
                return;

            Gizmos.color = new Color(0.1f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);
        }
    }
}
