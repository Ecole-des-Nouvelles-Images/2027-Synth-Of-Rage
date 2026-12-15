using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    public sealed class HealthPickupSpawner : MonoBehaviour
    {
        [Header("Pickup")]
        [SerializeField] private GameObject _pickupPrefab;

        [Header("Spawn")]
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private Vector3 _spawnOffset = Vector3.up * 0.5f;

        [Header("Physics")]
        [SerializeField] private bool _addImpulse = true;
        [SerializeField, Min(0f)] private float _upwardForce = 3f;
        [SerializeField, Min(0f)] private float _randomForce = 1.5f;

        public void SpawnPickup()
        {
            if (_pickupPrefab == null)
            {
                UnityEngine.Debug.LogWarning($"[{nameof(HealthPickupSpawner)}] Pickup prefab is not assigned on {name}.", this);
                return;
            }

            Vector3 position = _spawnPoint != null
                ? _spawnPoint.position
                : transform.position + _spawnOffset;

            // No parent is assigned: the pickup remains in the scene independently
            // of the trash can and its fragment cleanup.
            // Match the spawner's world-space Y rotation while keeping the pickup upright.
            Quaternion spawnRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            GameObject pickup = Instantiate(
                _pickupPrefab,
                position,
                spawnRotation
            );

            if (pickup == null)
            {
                UnityEngine.Debug.LogError($"[{nameof(HealthPickupSpawner)}] Failed to instantiate pickup on {name}.", this);
                return;
            }

            UnityEngine.Debug.Log($"[{nameof(HealthPickupSpawner)}] Spawned {pickup.name} at {position}.", pickup);

            if (!_addImpulse)
                return;

            Rigidbody rb = pickup.GetComponent<Rigidbody>();

            if (rb == null)
                return;

            Vector3 randomDirection = new Vector3(
                Random.Range(-1f, 1f),
                0f,
                Random.Range(-1f, 1f)
            ).normalized;

            Vector3 force =
                Vector3.up * _upwardForce +
                randomDirection * _randomForce;

            rb.AddForce(force, ForceMode.Impulse);
        }
    }
}