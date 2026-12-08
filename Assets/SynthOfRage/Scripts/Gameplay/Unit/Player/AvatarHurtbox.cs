using SynthOfRage.Scripts.Gameplay.Interfaces;
using UnityEngine;
using UnityEngine.Playables;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    public class AvatarHurtbox : MonoBehaviour
    {
        public int Damage = 10;
        
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<IDamageable>() != null && other.CompareTag("Ennemi"))
            {
                UnityEngine.Debug.Log("Hurtbox collided with " + other.transform.name);
                other.GetComponent<IDamageable>().TakeDamage(Damage);
            }
        }

        [ContextMenu("Play Timeline")]
        public void PlayTimeline()
        {
            PlayableDirector playableDirector = gameObject.GetComponent<PlayableDirector>();

            playableDirector.Play();
        }
    }
}