using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New Distance AttackState", menuName = "SO/States/Attack/Distance", order = 0)]
    public class AttackDistanceStateSO : ScriptableObject
    {
        [SerializeField] private GameObject _projectile;
        public GameObject Projectile => _projectile;
        
        [SerializeField] private float _damage;
        public float Damage => _damage;
        
        [SerializeField] private float _lifeTime;
        public float LifeTime => _lifeTime;
    }
}