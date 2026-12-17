using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Camera
{
    [ExecuteAlways]
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class VPerspectiveMatrixController : MonoBehaviour
    {
        [FormerlySerializedAs("enableCustomProjection")]
        [Header("Projection")]
        [SerializeField] private bool _enableCustomProjection = true;

        [FormerlySerializedAs("depthCompression")]
        [Tooltip("Positive = Perspective compression. Negative = Optical zoom. 0 = Standard perspective.")]
        [SerializeField, Range(-50f, 50f)]
        private float _depthCompression;

        [FormerlySerializedAs("zoomSensitivity")]
        [Header("Zoom")]
        [Tooltip("Zoom sensitivity for negative compression values.")]
        [SerializeField, Min(0f)]
        private float _zoomSensitivity = 0.05f;

        [FormerlySerializedAs("horizontalScale")]
        [Header("Projection Scale")]
        [SerializeField, Range(0.5f, 1.5f)]
        private float _horizontalScale = 1f;

        [FormerlySerializedAs("verticalScale")] [SerializeField, Range(0.5f, 1.5f)]
        private float _verticalScale = 1f;

        [FormerlySerializedAs("showDebug")]
        [Header("Debug")]
        [SerializeField] private bool _showDebug;

        private UnityEngine.Camera _targetCamera;

        public float DepthCompression => _depthCompression;

        private void OnEnable()
        {
            _targetCamera = GetComponent<UnityEngine.Camera>();
            ApplyProjection();
        }

        private void OnDisable()
        {
            RestoreProjection();
        }

        private void OnValidate()
        {
            _depthCompression = Mathf.Clamp(_depthCompression, -50f, 50f);
            _zoomSensitivity = Mathf.Max(0f, _zoomSensitivity);

            if (isActiveAndEnabled)
                ApplyProjection();
        }

        private void LateUpdate()
        {
            if (_targetCamera == null)
                _targetCamera = GetComponent<UnityEngine.Camera>();

            ApplyProjection();
        }

        private void ApplyProjection()
        {
            if (_targetCamera == null)
                return;

            if (!_enableCustomProjection)
            {
                RestoreProjection();
                return;
            }

            if (_targetCamera.orthographic)
                return;

            float near = _targetCamera.nearClipPlane;
            float far = _targetCamera.farClipPlane;

            if (near <= 0f || far <= near)
                return;

            float compression = _depthCompression;

            // Base perspective projection.
            Matrix4x4 projection = Matrix4x4.Perspective(
                _targetCamera.fieldOfView,
                _targetCamera.aspect,
                near,
                far
            );

            // Positive compression:
            // Custom perspective with an offset homogeneous denominator.
            if (compression > 0f)
            {
                float n = near;
                float f = far;
                float k = compression;

                // Preserve the near and far clipping planes.
                float a = (f + n + 2f * k) / (f - n);
                float b = -n - k - a * n;

                projection.m22 = -a;
                projection.m23 = b;

                projection.m32 = -1f;
                projection.m33 = k;
            }
            // Negative compression:
            // Standard perspective with optical zoom.
            else if (compression < 0f)
            {
                float zoom = 1f + Mathf.Abs(compression) * _zoomSensitivity;

                projection.m00 *= zoom;
                projection.m11 *= zoom;
            }

            // Independent horizontal / vertical scaling.
            projection.m00 *= _horizontalScale;
            projection.m11 *= _verticalScale;

            _targetCamera.projectionMatrix = projection;

            if (_showDebug)
            {
                UnityEngine.Debug.Log(
                    $"Custom Projection Applied | " +
                    $"Compression: {compression:F2} | " +
                    $"Zoom: {(compression < 0f ? 1f + Mathf.Abs(compression) * _zoomSensitivity : 1f):F2} | " +
                    $"FOV: {_targetCamera.fieldOfView:F2} | " +
                    $"Aspect: {_targetCamera.aspect:F2}",
                    this
                );
            }
        }

        public void RestoreProjection()
        {
            if (_targetCamera == null)
                _targetCamera = GetComponent<UnityEngine.Camera>();

            if (_targetCamera != null)
                _targetCamera.ResetProjectionMatrix();
        }
    }
}
