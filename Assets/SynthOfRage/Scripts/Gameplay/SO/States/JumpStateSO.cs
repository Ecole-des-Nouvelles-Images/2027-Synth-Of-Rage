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
        [Header("Jump")]
        [SerializeField, Min(0f)] private float _jumpHeight = 2f;
        [SerializeField, Min(0.01f)] private float _jumpDurationMultiplier = 1f;
        [SerializeField] private AnimationCurve _jumpCurve = new(
            new Keyframe(0f, 0f),
            new Keyframe(0.5f, 1f),
            new Keyframe(1f, 0f));

        [Header("Air Control")]
        [Tooltip("Maximum horizontal speed in the air, relative to Move Speed.")]
        [SerializeField, Min(0.1f)] private float _airSpeedMultiplier = 1.35f;
        [Tooltip("How strongly directional input can steer the player in the air. 0 disables air steering.")]
        [Range(0f, 1f)]
        [SerializeField] private float _airControl = 0.5f;

        [Header("Takeoff Momentum")]
        [Range(0f, 1f)]
        [SerializeField] private float _takeoffMomentum = 0.5f;
        [SerializeField, Min(0.1f)] private float _maxTakeoffSpeedMultiplier = 1.25f;
        [SerializeField, Min(0f)] private float _airAcceleration = 12f;
        public float JumpHeight => _jumpHeight;
        public float JumpDurationMultiplier => _jumpDurationMultiplier;
        public AnimationCurve JumpCurve => _jumpCurve;
        public float AirSpeedMultiplier => _airSpeedMultiplier;
        public float AirControl => _airControl;
        public float TakeoffMomentum => _takeoffMomentum;
        public float MaxTakeoffSpeedMultiplier => _maxTakeoffSpeedMultiplier;
        public float AirAcceleration => _airAcceleration;

        protected override void OnValidate()
        {
            base.OnValidate();

            _jumpHeight = Mathf.Max(0f, _jumpHeight);
            _jumpDurationMultiplier = Mathf.Max(0.01f, _jumpDurationMultiplier);
            _airSpeedMultiplier = Mathf.Max(0.1f, _airSpeedMultiplier);
            _airControl = Mathf.Clamp01(_airControl);
            _takeoffMomentum = Mathf.Clamp01(_takeoffMomentum);
            _maxTakeoffSpeedMultiplier = Mathf.Max(0.1f, _maxTakeoffSpeedMultiplier);
            _airAcceleration = Mathf.Max(0f, _airAcceleration);

            if (_jumpCurve == null || _jumpCurve.length == 0)
            {
                _jumpCurve = new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(0.5f, 1f),
                    new Keyframe(1f, 0f));
            }
        }
    }
}