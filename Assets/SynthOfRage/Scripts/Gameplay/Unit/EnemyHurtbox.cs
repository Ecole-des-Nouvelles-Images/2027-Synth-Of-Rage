using SynthOfRage.Scripts.Gameplay.Common.Modules;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    /// <summary>
    /// Applies damage to the Player when this attack hitbox enters its collider.
    /// Uses HealthModule hit reactions when available, with IDamageable as a fallback
    /// for units using the newer UnitBase health implementation.
    /// </summary>
    public class EnemyHurtbox : MonoBehaviour
    {
        [Header("Damage")]
        [Min(0)]
        public int Damage = 10;

        [Header("Hit Reaction")]
        [SerializeField, Min(0f)] private float _knockbackDistance = 1.5f;
        [SerializeField, Min(0f)] private float _knockbackDuration = 0.15f;
        [SerializeField] private AnimationCurve _knockbackCurve =
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Min(0f)] private float _stunDuration = 0.25f;
        [SerializeField, Min(0f)] private float _blinkDuration = 0.3f;
        [SerializeField, Min(0.001f)] private float _blinkInterval = 0.05f;
        [SerializeField] private Color _blinkColor = Color.red;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || Damage <= 0 || !BelongsToPlayer(other.transform))
                return;

            // Prefer HealthModule because it handles HP, attack invincibility,
            // knockback, stun and blink in one call.
            HealthModule healthModule = other.GetComponentInParent<HealthModule>();

            if (healthModule != null)
            {
                if (healthModule.HP <= 0 || healthModule.IsAttackInvincible)
                    return;

                healthModule.ReceiveHit(
                    Damage,
                    transform.position,
                    _knockbackDistance,
                    _knockbackDuration,
                    _knockbackCurve,
                    _stunDuration,
                    _blinkDuration,
                    _blinkInterval,
                    _blinkColor);

                Log.Info(
                    $"[EnemyHurtbox] Hit confirmed: {other.name} | Damage: {Damage} | HealthModule",
                    this);

                return;
            }

            // Newer Avatar/UnitBase characters expose IDamageable instead
            // of the legacy HealthModule. Do not apply both damage paths.
            MonoBehaviour[] parents = other.GetComponentsInParent<MonoBehaviour>(true);

            foreach (MonoBehaviour component in parents)
            {
                if (component is not IDamageable damageable)
                    continue;

                damageable.Hit(Damage);

                Log.Info(
                    $"[EnemyHurtbox] Hit confirmed: {other.name} | Damage: {Damage} | IDamageable",
                    this);

                return;
            }

            Log.Warn(
                $"[EnemyHurtbox] Player '{other.name}' has neither HealthModule nor IDamageable in its hierarchy.",
                other);
        }

        private static bool BelongsToPlayer(Transform target)
        {
            Transform current = target;

            while (current != null)
            {
                if (current.CompareTag("Player"))
                    return true;

                current = current.parent;
            }

            return false;
        }

        private void OnValidate()
        {
            Damage = Mathf.Max(0, Damage);
            _knockbackDistance = Mathf.Max(0f, _knockbackDistance);
            _knockbackDuration = Mathf.Max(0f, _knockbackDuration);
            _stunDuration = Mathf.Max(0f, _stunDuration);
            _blinkDuration = Mathf.Max(0f, _blinkDuration);
            _blinkInterval = Mathf.Max(0.001f, _blinkInterval);
        }
    }
}
