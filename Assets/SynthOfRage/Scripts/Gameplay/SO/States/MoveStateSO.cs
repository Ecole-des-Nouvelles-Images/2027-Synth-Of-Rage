using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Data of the Move state, with its own named fields (replaces the shared "MainValue" hack).
    /// Paired with <c>AvatarStateMove</c> by the owning unit's factory (<c>UnitBase.CreateState</c>).
    /// </summary>
    [CreateAssetMenu(fileName = "New MoveState", menuName = "SO/States/Movement/Move", order = 10)]
    public class MoveStateSO : GenericStateSO
    {
        [Header("Properties")]
        [SerializeField] private float _moveSpeed = 5f;
        [SerializeField] private float _acceleration = 40f;

        public float MoveSpeed => _moveSpeed;
        public float Acceleration => _acceleration;
    }
}
