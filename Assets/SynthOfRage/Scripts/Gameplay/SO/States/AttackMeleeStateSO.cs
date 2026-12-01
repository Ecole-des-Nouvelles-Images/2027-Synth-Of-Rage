using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New Melee AttackState", menuName = "SO/States/Attack/Melee", order = 0)]
    public class AttackMeleeStateSO : StateSO
    {
        [Header("Base properties")]
        [SerializeField] private Mesh _hitboxMesh;
        public Mesh HitboxMesh => _hitboxMesh;
        [SerializeField] private int _damage;
        public int Damage => _damage;

        [Header("In-Rhythm overrides")]
        [SerializeField] private bool _hasRhythmEffects;
        public bool HasRhythmEffect => _hasRhythmEffects;

        [ShowIf(nameof(_hasRhythmEffects))]
        [SerializeField] private float _rhythmDamageMultiplier;
        public float RhythmDamageMultiplier => _rhythmDamageMultiplier;
    }
}
