using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Gameplay.Unit;
using SynthOfRage.Scripts.Gameplay.Unit.CombatContainer;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Dev.Vincent
{
    [DisallowMultipleComponent]
    public sealed class TrashCanBreakable : MonoBehaviour, IDamageable
    {
        [FormerlySerializedAs("fragments")]
        [Header("Fragments")]
        [SerializeField] private Rigidbody[] _fragments;

        [FormerlySerializedAs("fragmentShrinkDelay")]
        [Header("Fragment Cleanup")]
        [SerializeField, Min(0f)] private float _fragmentShrinkDelay = 0.5f;
        [FormerlySerializedAs("fragmentShrinkDuration")] [SerializeField, Min(0.01f)] private float _fragmentShrinkDuration = 0.4f;

        [FormerlySerializedAs("explosionForce")]
        [Header("Physics")]
        [SerializeField, Min(0f)] private float _explosionForce = 5f;
        [FormerlySerializedAs("upwardForce")] [SerializeField, Min(0f)] private float _upwardForce = 2f;
        [FormerlySerializedAs("randomTorque")] [SerializeField, Min(0f)] private float _randomTorque = 3f;

        [FormerlySerializedAs("physicalCollider")]
        [Header("Collision")]
        [Tooltip("Physical collider that blocks the player while the trash can is intact. It is disabled when the trash can breaks.")]
        [SerializeField] private Collider _physicalCollider;
        [FormerlySerializedAs("collisionMode")] [SerializeField] private CollisionDetectionMode _collisionMode =
            CollisionDetectionMode.ContinuousDynamic;

        [FormerlySerializedAs("hitsToBreak")]
        [Header("Durability")]
        [SerializeField, Min(1)] private int _hitsToBreak = 3;
        [FormerlySerializedAs("shakeDuration")] [SerializeField, Min(0.01f)] private float _shakeDuration = 0.12f;
        [FormerlySerializedAs("shakeMagnitude")] [SerializeField, Min(0f)] private float _shakeMagnitude = 0.035f;
        [FormerlySerializedAs("shakeTarget")]
        [Tooltip("Prefer assigning the visual mesh root so the trigger and physics root stay still.")]
        [SerializeField] private Transform _shakeTarget;

        [FormerlySerializedAs("enemySpawner")]
        [Header("Enemy Spawn")]
        [SerializeField] private CombatSpawner _enemySpawner;
        [FormerlySerializedAs("enemyPrefab")] [SerializeField] private GameObject _enemyPrefab;

        [FormerlySerializedAs("healthPickupSpawner")]
        [Header("Health Pickup")]
        [SerializeField] private HealthPickupSpawner _healthPickupSpawner;

        private bool _broken;
        private int _currentHits;
        private int _pendingDamage;
        private int _pendingHitCount;
        private Vector3 _pendingHitPosition;
        private float _shakeTimer;
        private Vector3 _shakeOrigin;
        private Transform _activeShakeTarget;

        private Vector3[] _fragmentInitialScales;
        private float _fragmentCleanupTimer;

        private void Awake()
        {
            _activeShakeTarget = _shakeTarget != null ? _shakeTarget : transform;
            _shakeOrigin = _activeShakeTarget.localPosition;

            _fragmentInitialScales = new Vector3[_fragments != null ? _fragments.Length : 0];

            for (int i = 0; i < _fragmentInitialScales.Length; i++)
            {
                if (_fragments != null)
                {
                    Rigidbody rb = _fragments[i];
                    if (!rb) continue;

                    _fragmentInitialScales[i] = rb.transform.localScale;

                    rb.isKinematic = true;
                    rb.useGravity = false;
                    rb.detectCollisions = false;
                    rb.collisionDetectionMode = _collisionMode;
                }
            }
        }

        /// <summary>
        /// Receives damage through the shared IDamageable contract.
        /// Damage is accumulated and applied on FixedUpdate.
        /// </summary>
        public void Hit(int amount)
        {
            if (_broken || amount <= 0)
                return;

            _pendingDamage += amount;
            _pendingHitCount++;
            _pendingHitPosition = transform.position - transform.forward;
        }

        private void FixedUpdate()
        {
            if (_pendingDamage > 0 && !_broken)
            {
                _currentHits += _pendingDamage;
                _pendingDamage = 0;

                if (_pendingHitCount > 0)
                    StartShake();

                _pendingHitCount = 0;

                if (_currentHits >= Mathf.Max(1, _hitsToBreak))
                    Break(_pendingHitPosition);
            }

            UpdateShake();

            if (_broken)
                UpdateFragmentCleanup();
        }

        private void StartShake()
        {
            if (_activeShakeTarget == null || _shakeMagnitude <= 0f || _shakeDuration <= 0f)
                return;

            _shakeTimer = _shakeDuration;
        }

        private void UpdateShake()
        {
            if (_activeShakeTarget == null)
                return;

            if (_shakeTimer <= 0f)
            {
                _activeShakeTarget.localPosition = _shakeOrigin;
                return;
            }

            _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.fixedDeltaTime);
            float progress = _shakeDuration > 0f ? _shakeTimer / _shakeDuration : 0f;
            Vector3 offset = Random.insideUnitSphere * (_shakeMagnitude * progress);
            _activeShakeTarget.localPosition = _shakeOrigin + offset;

            if (_shakeTimer <= 0f)
                _activeShakeTarget.localPosition = _shakeOrigin;
        }

        private void Break(Vector3 hitPosition)
        {
            _broken = true;
            _pendingDamage = 0;
            _pendingHitCount = 0;
            _fragmentCleanupTimer = 0f;

            // Remove the solid collision so the player can pass through the destroyed prop.
            if (_physicalCollider != null)
                _physicalCollider.enabled = false;

            if (_activeShakeTarget != null)
                _activeShakeTarget.localPosition = _shakeOrigin;

            Vector3 explosionDirection = (transform.position - hitPosition).normalized;

            for (int i = 0; i < _fragments.Length; i++)
            {
                Rigidbody rb = _fragments[i];
                if (!rb) continue;

                // Activation physique
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.detectCollisions = true;

                // Collision réelle
                rb.collisionDetectionMode = _collisionMode;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                // Propulsion
                Vector3 direction =
                    (explosionDirection + Vector3.up * _upwardForce).normalized;

                rb.AddForce(
                    direction * _explosionForce,
                    ForceMode.Impulse
                );

                rb.AddTorque(
                    Random.insideUnitSphere * _randomTorque,
                    ForceMode.Impulse
                );
            }

            if (_enemySpawner != null && _enemyPrefab != null)
                _enemySpawner.SpawnEnemy(_enemyPrefab);

            // Spawn independently of the fragment cleanup.
            if (_healthPickupSpawner != null)
                _healthPickupSpawner.SpawnPickup();
            else
                Log.Warn(
                    $"[{nameof(TrashCanBreakable)}] No HealthPickupSpawner assigned on {name}.",
                    this);
        }

        private void UpdateFragmentCleanup()
        {
            _fragmentCleanupTimer += Time.fixedDeltaTime;

            if (_fragmentCleanupTimer < _fragmentShrinkDelay)
                return;

            float shrinkProgress = Mathf.Clamp01(
                (_fragmentCleanupTimer - _fragmentShrinkDelay) /
                _fragmentShrinkDuration
            );

            for (int i = 0; i < _fragments.Length; i++)
            {
                Rigidbody rb = _fragments[i];
                if (!rb) continue;

                // Stop physics while the fragment is being removed.
                if (shrinkProgress <= 0f)
                {
                    rb.detectCollisions = false;
                    rb.isKinematic = true;
                }

                rb.transform.localScale = Vector3.Lerp(
                    _fragmentInitialScales[i],
                    Vector3.zero,
                    shrinkProgress
                );

                if (shrinkProgress >= 1f)
                    Destroy(rb.gameObject);
            }

            if (shrinkProgress >= 1f)
                enabled = false;
        }

        private void OnDisable()
        {
            _pendingDamage = 0;
            _pendingHitCount = 0;
            _shakeTimer = 0f;

            if (_activeShakeTarget != null)
                _activeShakeTarget.localPosition = _shakeOrigin;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _hitsToBreak = Mathf.Max(1, _hitsToBreak);
            _shakeDuration = Mathf.Max(0.01f, _shakeDuration);
            _shakeMagnitude = Mathf.Max(0f, _shakeMagnitude);
            _explosionForce = Mathf.Max(0f, _explosionForce);
            _upwardForce = Mathf.Max(0f, _upwardForce);
            _randomTorque = Mathf.Max(0f, _randomTorque);
            _fragmentShrinkDelay = Mathf.Max(0f, _fragmentShrinkDelay);
            _fragmentShrinkDuration = Mathf.Max(0.01f, _fragmentShrinkDuration);
        }
#endif
    }
}
