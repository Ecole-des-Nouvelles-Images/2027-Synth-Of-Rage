using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New Melee AttackState", menuName = "SO/States/Attack/Melee", order = 0)]
    public class AttackMeleeStateSO : StateSO
    {
        [SerializeField] private Mesh _colliderMesh;
        public Mesh ColliderMesh => _colliderMesh;
        
        [SerializeField] private Vector3 _meshSize;
        public Vector3 MeshSize => _meshSize;
        
        [SerializeField] private Vector3 _meshOffset;
        public Vector3 MeshOffset => _meshOffset;
        
        [SerializeField] private int _damage;
        public int Damage => _damage;
        
        [SerializeField] private int _boostedDamage;
        public int BoostedDamage => _boostedDamage;
    }
}