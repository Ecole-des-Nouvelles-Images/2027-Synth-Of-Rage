using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New Melee AttackState", menuName = "SO/States/Attack/Melee", order = 0)]
    public class AttackMeleeStateSO : AttackStateSO
    {
        [Header("Melee properties")]
        [SerializeField] private Mesh _hitboxMesh;
        public Mesh HitboxMesh => _hitboxMesh;

        [Header("In-Rhythm overrides")]
        [SerializeField] private bool _hasRhythmEffects;
        public bool HasRhythmEffect => _hasRhythmEffects;

        [ShowIf(nameof(_hasRhythmEffects))]
        [SerializeField] private float _rhythmDamageMultiplier;
        public float RhythmDamageMultiplier => _rhythmDamageMultiplier;
        
        [SerializeField] private string _animatorStateName;
        public string AnimatorStateName => _animatorStateName;
    }
}