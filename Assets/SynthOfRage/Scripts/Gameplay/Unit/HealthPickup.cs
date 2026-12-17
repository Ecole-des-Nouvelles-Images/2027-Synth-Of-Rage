using System.Collections;
using SynthOfRage.Scripts.Gameplay.Common.Modules;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    public sealed class HealthPickup : MonoBehaviour
    {
        [Header("Healing")]
        [SerializeField, Min(1)] private int _healAmount = 20;

        [Header("Pickup")]
        [SerializeField] private bool _destroyOnPickup = true;
        [SerializeField] private string _playerTag = "Player";

        [Header("Colliders")]
        [SerializeField] private Collider _triggerCollider;
        [SerializeField] private Collider _physicalCollider;

        [Header("Feedback")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Color _failedPickupColor = Color.red;
        [SerializeField, Min(0.01f)] private float _failedPickupFlashDuration = 1f;

        private HealthPickupTriggerRelay _triggerRelay;
        private bool _flashInProgress;
        private Color _originalSpriteColor;

        private void Awake()
        {
            if (_triggerCollider == null || _physicalCollider == null)
            {
                UnityEngine.Debug.LogError(
                    "[HealthPickup] Assign both a Trigger Collider and a Physical Collider.",
                    this);
                enabled = false;
                return;
            }

            if (_triggerCollider == _physicalCollider)
            {
                UnityEngine.Debug.LogError(
                    "[HealthPickup] Trigger Collider and Physical Collider must be two different colliders.",
                    this);
                enabled = false;
                return;
            }

            if (_spriteRenderer == null)
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);

            if (_spriteRenderer != null)
                _originalSpriteColor = _spriteRenderer.color;
            else
                UnityEngine.Debug.LogWarning("[HealthPickup] No SpriteRenderer assigned or found on this pickup.", this);

            _triggerCollider.isTrigger = true;
            _physicalCollider.isTrigger = false;

            // Attach the relay to the selected trigger collider only.
            _triggerRelay = _triggerCollider.GetComponent<HealthPickupTriggerRelay>();

            if (_triggerRelay == null)
                _triggerRelay = _triggerCollider.gameObject.AddComponent<HealthPickupTriggerRelay>();

            _triggerRelay.SetOwner(this);
        }

        internal void TryPickup(Collider other)
        {
            if (!enabled || !other.CompareTag(_playerTag))
                return;

            UnityEngine.Debug.Log(
                $"[HealthPickup] Player detected by trigger '{_triggerCollider.name}'.",
                this);

            HealthModule health = other.GetComponentInParent<HealthModule>();

            if (health == null)
            {
                UnityEngine.Debug.LogWarning(
                    "[HealthPickup] Player detected, but no HealthModule was found on the player or its parents.",
                    this);
                return;
            }

            int restoredHP = health.Heal(_healAmount);

            // Do not consume the pickup when the player is already at full health
            // or when no health could be restored.
            if (restoredHP <= 0)
            {
                UnityEngine.Debug.Log("[HealthPickup] No HP restored. Flashing the pickup red.", this);
                StartFailedPickupFeedback();
                return;
            }

            UnityEngine.Debug.Log($"[HealthPickup] Restored {restoredHP} HP.", this);

            if (_destroyOnPickup)
                Destroy(gameObject);
        }

        private void StartFailedPickupFeedback()
        {
            if (_flashInProgress || _spriteRenderer == null)
                return;

            StartCoroutine(FlashPickupRed());
        }

        private IEnumerator FlashPickupRed()
        {
            _flashInProgress = true;
            _spriteRenderer.color = _failedPickupColor;

            yield return new WaitForSeconds(_failedPickupFlashDuration);

            if (_spriteRenderer != null)
                _spriteRenderer.color = _originalSpriteColor;

            _flashInProgress = false;
        }

        private void OnDestroy()
        {
            if (_triggerRelay != null)
                _triggerRelay.ClearOwner(this);
        }
    }

    /// <summary>
    /// Forwards trigger events from the specifically selected pickup trigger collider.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class HealthPickupTriggerRelay : MonoBehaviour
    {
        private HealthPickup _owner;

        public void SetOwner(HealthPickup owner)
        {
            _owner = owner;
        }

        public void ClearOwner(HealthPickup owner)
        {
            if (_owner == owner)
                _owner = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            _owner?.TryPickup(other);
        }
    }
}