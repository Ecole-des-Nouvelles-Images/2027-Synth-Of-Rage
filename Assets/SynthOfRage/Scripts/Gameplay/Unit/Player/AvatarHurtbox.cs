using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    public class AvatarHurtbox : MonoBehaviour
    {
        public int Damage = 10;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null)
                return;

            // Check whether the collider or one of its parents has the Enemy tag.
            bool isEnemy = false;

            Transform current = other.transform;

            while (current != null)
            {
                if (current.CompareTag("Enemy"))
                {
                    isEnemy = true;
                    break;
                }

                current = current.parent;
            }

            if (!isEnemy)
                return;

            // Find IDamageable on the collider or any of its parents.
            IDamageable damageable = other.GetComponentInParent<IDamageable>();

            if (damageable == null)
            {
                Log.Warn(
                    $"[AvatarHurtbox] Enemy '{other.name}' has no IDamageable component in its hierarchy.",
                    other
                );

                return;
            }

            Log.Info(
                $"[AvatarHurtbox] Hit confirmed: {other.name} | Damage: {Damage}",
                this
            );

            damageable.Hit(Damage);
        }
    }
}