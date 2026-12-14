
using UnityEngine;

namespace _Dev.Vincent
{
    public class TrashCanBreakable : MonoBehaviour
    {
        [Header("Fragments")]
        [SerializeField] private Rigidbody[] fragments;

        [Header("Physics")]
        [SerializeField] private float explosionForce = 5f;
        [SerializeField] private float upwardForce = 2f;
        [SerializeField] private float randomTorque = 3f;

        [Header("Collision")]
        [SerializeField] private CollisionDetectionMode collisionMode =
            CollisionDetectionMode.ContinuousDynamic;

        private bool _broken;

        private void Awake()
        {
            foreach (Rigidbody rb in fragments)
            {
                if (rb == null) continue;

                rb.isKinematic = true;
                rb.useGravity = false;
                rb.collisionDetectionMode = collisionMode;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_broken) return;

            if (other.gameObject.layer != LayerMask.NameToLayer("Hitbox"))
                return;

            if (!other.CompareTag("PlayerHitbox"))
                return;

            Break(other.transform.position);
        }

        private void Break(Vector3 hitPosition)
        {
            _broken = true;

            Vector3 explosionDirection =
                (transform.position - hitPosition).normalized;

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
        }
    }
}
