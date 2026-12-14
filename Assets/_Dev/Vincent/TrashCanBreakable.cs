using UnityEngine;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Gameplay.Unit.CombatContainer;

namespace _Dev.Vincent
{
}

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    [DisallowMultipleComponent]
    public sealed class TrashCanBreakable : MonoBehaviour, IDamageable
    {
        [Header("Fragments")]
        [SerializeField] private Rigidbody[] fragments;

        [Header("Physics")]
        [SerializeField, Min(0f)] private float explosionForce = 5f;
        [SerializeField, Min(0f)] private float upwardForce = 2f;
        [SerializeField, Min(0f)] private float randomTorque = 3f;

        [Header("Collision")]
        [Tooltip("Physical collider that blocks the player while the trash can is intact. It is disabled when the trash can breaks.")]
        [SerializeField] private Collider physicalCollider;
        [SerializeField] private CollisionDetectionMode collisionMode =
            CollisionDetectionMode.ContinuousDynamic;

        [Header("Durability")]
        [SerializeField, Min(1)] private int hitsToBreak = 3;
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.12f;
        [SerializeField, Min(0f)] private float shakeMagnitude = 0.035f;
        [Tooltip("Prefer assigning the visual mesh root so the trigger and physics root stay still.")]
        [SerializeField] private Transform shakeTarget;

        [Header("Enemy Spawn")]
        [SerializeField] private CombatSpawner enemySpawner;
        [SerializeField] private GameObject enemyPrefab;

        private bool broken;
        private int currentHits;
        private int pendingDamage;
        private int pendingHitCount;
        private Vector3 pendingHitPosition;
        private float shakeTimer;
        private Vector3 shakeOrigin;
        private Transform activeShakeTarget;

        private void Awake()
        {
            activeShakeTarget = shakeTarget != null ? shakeTarget : transform;
            shakeOrigin = activeShakeTarget.localPosition;

            foreach (Rigidbody rb in fragments)
            {
                if (rb == null) continue;

                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = false;
                rb.collisionDetectionMode = collisionMode;
            }
        }

        /// <summary>
        /// Receives damage through the shared IDamageable contract.
        /// Damage is accumulated and applied on FixedUpdate.
        /// </summary>
        public void Hit(int amount)
        {
            if (broken || amount <= 0)
                return;

            pendingDamage += amount;
            pendingHitCount++;
            pendingHitPosition = transform.position - transform.forward;
        }

        private void FixedUpdate()
        {
            if (pendingDamage > 0 && !broken)
            {
                currentHits += pendingDamage;
                pendingDamage = 0;

                if (pendingHitCount > 0)
                    StartShake();

                pendingHitCount = 0;

                if (currentHits >= Mathf.Max(1, hitsToBreak))
                    Break(pendingHitPosition);
            }

            UpdateShake();
        }

        private void StartShake()
        {
            if (activeShakeTarget == null || shakeMagnitude <= 0f || shakeDuration <= 0f)
                return;

            shakeTimer = shakeDuration;
        }

        private void UpdateShake()
        {
            if (activeShakeTarget == null)
                return;

            if (shakeTimer <= 0f)
            {
                activeShakeTarget.localPosition = shakeOrigin;
                return;
            }

            shakeTimer = Mathf.Max(0f, shakeTimer - Time.fixedDeltaTime);
            float progress = shakeDuration > 0f ? shakeTimer / shakeDuration : 0f;
            Vector3 offset = Random.insideUnitSphere * (shakeMagnitude * progress);
            activeShakeTarget.localPosition = shakeOrigin + offset;

            if (shakeTimer <= 0f)
                activeShakeTarget.localPosition = shakeOrigin;
        }

        private void Break(Vector3 hitPosition)
        {
            broken = true;
            pendingDamage = 0;
            pendingHitCount = 0;

            // Remove the solid collision so the player can pass through the destroyed prop.
            if (physicalCollider != null)
                physicalCollider.enabled = false;

            if (activeShakeTarget != null)
                activeShakeTarget.localPosition = shakeOrigin;

            Vector3 explosionDirection = (transform.position - hitPosition).normalized;

            foreach (Rigidbody rb in fragments)
            {
                if (rb == null) continue;

                // Activation physique
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.detectCollisions = true;

                // Collision réelle
                rb.collisionDetectionMode = collisionMode;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                // Propulsion
                Vector3 direction =
                    (explosionDirection + Vector3.up * upwardForce).normalized;

                rb.AddForce(
                    direction * explosionForce,
                    ForceMode.Impulse
                );

                rb.AddTorque(
                    Random.insideUnitSphere * randomTorque,
                    ForceMode.Impulse
                );
            }

            if (enemySpawner != null && enemyPrefab != null)
                enemySpawner.SpawnEnemy(enemyPrefab);
        }

        private void OnDisable()
        {
            pendingDamage = 0;
            pendingHitCount = 0;
            shakeTimer = 0f;

            if (activeShakeTarget != null)
                activeShakeTarget.localPosition = shakeOrigin;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            hitsToBreak = Mathf.Max(1, hitsToBreak);
            shakeDuration = Mathf.Max(0.01f, shakeDuration);
            shakeMagnitude = Mathf.Max(0f, shakeMagnitude);
            explosionForce = Mathf.Max(0f, explosionForce);
            upwardForce = Mathf.Max(0f, upwardForce);
            randomTorque = Mathf.Max(0f, randomTorque);
        }
#endif
    }
}