using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Data of the Jump state, with its own named fields (replaces the shared "MainValue" hack).
    /// Paired with <c>AvatarStateJump</c> by the owning unit's factory (<c>UnitBase.CreateState</c>).
    /// </summary>
    [CreateAssetMenu(fileName = "New JumpState", menuName = "SO/States/Movement/Jump", order = 11)]
    public class JumpStateSO : GenericStateSO
    {
        [Header("Properties")]
        [SerializeField] private float _jumpForce = 12f;
        [Range(0f, 1f)]
        [SerializeField] private float _airControl = 0.5f;
        [Tooltip("Frames after leaving the ground during which a jump is still accepted")]
        [SerializeField] private int _coyoteFrames = 6;

        public float JumpForce => _jumpForce;
        public float AirControl => _airControl;
        public int CoyoteFrames => _coyoteFrames;
    }
}
