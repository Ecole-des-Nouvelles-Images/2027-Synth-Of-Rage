using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.SO.Camera
{
    [CreateAssetMenu(
        fileName = "VCameraPreset",
        menuName = "SynthOfRage/VCameraSystem/VCamera Preset"
    )]
    public class VCameraPresetSO : ScriptableObject
    {
        [FormerlySerializedAs("cameraOffset")]
        [Header("Camera Position")]
        [Tooltip(
            "Position locale de la caméra par rapport au Combat Center."
        )]
        [SerializeField] private Vector3 _cameraOffset;

        [FormerlySerializedAs("cameraRotation")]
        [Header("Camera Rotation")]
        [Tooltip(
            "Rotation locale de la caméra par rapport au Combat Center."
        )]
        [SerializeField] private Vector3 _cameraRotation;

        [FormerlySerializedAs("movementSpaceRotation")]
        [Header("Movement Space")]
        [Tooltip(
            "Rotation appliquée au Movement Space pendant ce preset."
        )]
        [SerializeField] private Vector3 _movementSpaceRotation;

        [FormerlySerializedAs("fieldOfView")]
        [Header("Lens")]
        [Tooltip(
            "Vertical Field Of View de la caméra."
        )]
        [SerializeField] private float _fieldOfView = 60f;

        public Vector3 CameraOffset => _cameraOffset;

        public Vector3 CameraRotation => _cameraRotation;

        public Vector3 MovementSpaceRotation =>
            _movementSpaceRotation;

        public float FieldOfView => _fieldOfView;
    }
}