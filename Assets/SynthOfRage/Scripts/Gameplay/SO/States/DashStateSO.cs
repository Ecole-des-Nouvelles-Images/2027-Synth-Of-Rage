using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Data of the Dash state, with its own named fields (replaces the shared "MainValue" hack).
    /// Paired with <c>AvatarStateDash</c> by the owning unit's factory (<c>UnitBase.CreateState</c>).
    /// </summary>
    [CreateAssetMenu(fileName = "New DashState", menuName = "SO/States/Movement/Dash", order = 12)]
    public class DashStateSO : GenericStateSO
    {
        [Header("Properties")]
        [SerializeField] private float _dashDistance = 6f;
        [Tooltip("Dash duration in frames")]
        [SerializeField] private int _dashDuration = 12;
        [Tooltip("Cooldown in frames before another dash is accepted")]
        [SerializeField] private int _cooldown = 30;

        public float DashDistance => _dashDistance;
        public int DashDuration => _dashDuration;
        public int Cooldown => _cooldown;
    }
}
