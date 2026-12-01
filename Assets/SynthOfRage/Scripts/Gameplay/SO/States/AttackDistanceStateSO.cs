using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New Distance AttackState", menuName = "SO/States/Attack/Distance", order = 0)]
    public class AttackDistanceStateSO : StateSO
    {
        [Header("Base properties")]
        [SerializeField] private GameObject _projectile;
        public GameObject Projectile => _projectile;
        [SerializeField] private float _damage;
        public float Damage => _damage;
        [SerializeField] private float _lifeTime;
        public float LifeTime => _lifeTime;

        [Header("In-Rhythm overrides")]
        [SerializeField] private bool _inheritRhythmEffects;
        public bool HasRhythmEffect => _inheritRhythmEffects;

        [ShowIf(nameof(_inheritRhythmEffects))]
        [SerializeField] private float _rhythmDamageMultiplier;
        public float RhythmDamageMultiplier => _rhythmDamageMultiplier;
    }
}
