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
        [SerializeField, Min(0f)] private float _dashDistance = 6f;
        [Tooltip("Cooldown in fixed-update frames before another dash is accepted.")]
        [SerializeField, Min(0)] private int _cooldown = 30;

        [Header("Dash Curve")]
        [Tooltip("Evaluated over the owning state's normalized duration. The difference between consecutive samples determines the distance moved each frame.")]
        [SerializeField] private AnimationCurve _dashCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public float DashDistance => _dashDistance;
        public int Cooldown => _cooldown;
        public AnimationCurve DashCurve => _dashCurve;

        protected override void OnValidate()
        {
            base.OnValidate();

            _dashDistance = Mathf.Max(0f, _dashDistance);
            _cooldown = Mathf.Max(0, _cooldown);

            if (_dashCurve == null || _dashCurve.length == 0)
                _dashCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        }
    }
}