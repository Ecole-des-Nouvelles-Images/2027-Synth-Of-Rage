using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.SO.Camera
{
    [CreateAssetMenu(fileName = "VCameraShake_", menuName = "SynthOfRage/VCameraSystem/Camera Shake Preset")]
    public class VCameraShakePresetSO : ScriptableObject
    {
        public enum ShakeShape
        {
            Recoil,
            Bump,
            Explosion,
            Rumble
        }

        [FormerlySerializedAs("shape")]
        [Header("Shake")]
        [SerializeField] private ShakeShape _shape = ShakeShape.Rumble;
        [FormerlySerializedAs("duration")] [SerializeField, Min(0.01f)] private float _duration = 0.2f;
        [FormerlySerializedAs("direction")] [SerializeField] private Vector2 _direction = Vector2.right;
        [FormerlySerializedAs("power")] [SerializeField, Min(0f)] private float _power = 1f;

        public ShakeShape Shape => _shape;
        public float Duration => _duration;
        public float Power => _power;
        public Vector2 Direction => _direction.sqrMagnitude > 0.0001f ? _direction.normalized : Vector2.zero;

        private void OnValidate()
        {
            _duration = Mathf.Max(0.01f, _duration);
            _power = Mathf.Max(0f, _power);

            if (_direction.sqrMagnitude > 1f)
                _direction.Normalize();
        }
    }
}