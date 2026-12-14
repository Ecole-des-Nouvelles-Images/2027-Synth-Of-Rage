using SynthOfRage.Scripts.Gameplay.Interfaces;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    public class AvatarHurtbox : MonoBehaviour
    {
        public int Damage = 10;

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<IDamageable>() != null && other.CompareTag("Enemy"))
            {
                UnityEngine.Debug.Log("Hurtbox collided with " + other.transform.name);
                other.GetComponent<IDamageable>().Hit(Damage);
            }
        }
    }
}
