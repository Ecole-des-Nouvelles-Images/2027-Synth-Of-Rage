using SynthOfRage.Scripts.Gameplay.SO.Camera;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem.CameraShakes
{
    [RequireComponent(typeof(Collider))]
    public class CameraShakeTrigger : MonoBehaviour
    {
        public enum DirectionMode
        {
            Preset,
            Custom,
            TowardTarget,
            TowardSource
        }

        [FormerlySerializedAs("presetSo")]
        [Header("Shake")]
        [SerializeField] private VCameraShakePresetSO _presetSo;

        [FormerlySerializedAs("targetTag")]
        [Header("Trigger")]
        [SerializeField] private string _targetTag = "Player";
        [FormerlySerializedAs("playOnce")] [SerializeField] private bool _playOnce = true;

        [FormerlySerializedAs("directionMode")]
        [Header("Direction")]
        [SerializeField] private DirectionMode _directionMode = DirectionMode.Preset;

        [FormerlySerializedAs("customDirection")]
        [Tooltip("Utilisé uniquement avec Direction Mode = Custom.")]
        [SerializeField] private Vector2 _customDirection = Vector2.right;

        [FormerlySerializedAs("directionOrigin")]
        [Tooltip("Origine utilisée pour calculer Toward Target / Toward Source. Si vide, le Transform du Trigger est utilisé.")]
        [SerializeField] private Transform _directionOrigin;

        private bool _hasPlayed;

        private void OnTriggerEnter(Collider other)
        {
            if (_playOnce && _hasPlayed) return;
            if (!other.CompareTag(_targetTag)) return;
            if (_presetSo == null) return;

            _hasPlayed = true;

            switch (_directionMode)
            {
                case DirectionMode.Preset:
                    CameraShakeManager.PlayShake(_presetSo);
                    break;

                case DirectionMode.Custom:
                    CameraShakeManager.PlayShake(_presetSo, _customDirection);
                    break;

                case DirectionMode.TowardTarget:
                    PlayRelativeShake(other, false);
                    break;

                case DirectionMode.TowardSource:
                    PlayRelativeShake(other, true);
                    break;
            }
        }

        private void PlayRelativeShake(Collider other, bool reverse)
        {
            Vector3 origin = _directionOrigin != null ? _directionOrigin.position : transform.position;
            Vector3 targetPosition = other.bounds.center;
            Vector3 direction = targetPosition - origin;

            if (reverse) direction = -direction;

            CameraShakeManager.PlayShakeWorld(_presetSo, direction);
        }

        private void Reset()
        {
            Collider trigger = GetComponent<Collider>();

            if (trigger != null)
                trigger.isTrigger = true;
        }

        public void ResetTrigger() => _hasPlayed = false;
    }
}