
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Serialization;

namespace SynthOfRage.MaterialLibrary.Shaders.LightShafts
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SORLightShaftRealtime : MonoBehaviour
    {
        // =========================================================
        // CONE MESH
        // =========================================================

        [FormerlySerializedAs("coneMesh")]
        [Header("Cone Mesh")]

        [SerializeField]
        private MeshFilter _coneMesh;

        [FormerlySerializedAs("useMeshDimensions")] [SerializeField]
        private bool _useMeshDimensions = true;

        public enum ConeAxis
        {
            X,
            Y,
            Z
        }

        [FormerlySerializedAs("coneAxis")] [SerializeField]
        private ConeAxis _coneAxis = ConeAxis.Y;

        [FormerlySerializedAs("apexAtPositiveAxis")]
        [Tooltip("True if the cone apex is on the positive local axis.")]
        [SerializeField]
        private bool _apexAtPositiveAxis = true;

        // =========================================================
        // REALTIME LIGHT
        // =========================================================

        [FormerlySerializedAs("enableRealtimeLight")]
        [Header("Realtime Light")]

        [SerializeField]
        private bool _enableRealtimeLight;

        [FormerlySerializedAs("lightType")] [SerializeField]
        private LightType _lightType = LightType.Spot;

        [FormerlySerializedAs("lightColor")]
        [ColorUsage(true, true)]
        [SerializeField]
        private Color _lightColor = Color.white;

        [FormerlySerializedAs("lightIntensity")]
        [Min(0)]
        [SerializeField]
        private float _lightIntensity = 5f;

        [FormerlySerializedAs("lightRange")]
        [Min(0.01f)]
        [SerializeField]
        private float _lightRange = 20f;

        // =========================================================
        // SPOT ANGLE
        // =========================================================

        [FormerlySerializedAs("overrideSpotAngle")]
        [Header("Spot Angle")]

        [Tooltip("Automatically calculate the angle from the mesh.")]
        [SerializeField]
        private bool _overrideSpotAngle;

        [FormerlySerializedAs("overriddenSpotAngle")]
        [Range(1f, 179f)]
        [SerializeField]
        private float _overriddenSpotAngle = 60f;

        // =========================================================
        // SHADOWS
        // =========================================================

        [FormerlySerializedAs("enableShadows")]
        [Header("Realtime Shadows")]

        [SerializeField]
        private bool _enableShadows;

        [FormerlySerializedAs("shadowStrength")]
        [Range(0, 1)]
        [SerializeField]
        private float _shadowStrength = 0.8f;

        // =========================================================
        // ADVANCED
        // =========================================================

        [FormerlySerializedAs("shadowType")]
        [Header("Advanced")]

        [SerializeField]
        private LightShadows _shadowType = LightShadows.Soft;

        [FormerlySerializedAs("bounceIntensity")] [SerializeField]
        private float _bounceIntensity = 1f;

        // =========================================================
        // EMISSION COLOR SOURCE
        // =========================================================

        [FormerlySerializedAs("emissionRenderer")]
        [Header("Emission Color Source")]

        [SerializeField]
        private MeshRenderer _emissionRenderer;

        [FormerlySerializedAs("emissionMaterialIndex")] [SerializeField, Min(0)]
        private int _emissionMaterialIndex;

        private readonly List<Material> _emissionMaterials =
            new List<Material>(4);

        private static readonly int _emissionColorID =
            Shader.PropertyToID("_EmissionColor");

        // =========================================================
        // INTERNAL
        // =========================================================

        private Light _realtimeLight;

        private Transform _lightTransform;
        private Transform _meshTransform;

        private bool _initialized;
        private bool _dirty = true;

        private Matrix4x4 _lastRootMatrix;
        private Matrix4x4 _lastMeshMatrix;

        private Mesh _lastSharedMesh;

        // =========================================================
        // INITIALIZATION
        // =========================================================

        private void OnEnable()
        {
            Initialize();
            Synchronize(true);
        }

        private void OnValidate()
        {
            _lightIntensity = Mathf.Max(0f, _lightIntensity);
            _lightRange = Mathf.Max(0.01f, _lightRange);

            _overriddenSpotAngle =
                Mathf.Clamp(_overriddenSpotAngle, 1f, 179f);

            Initialize();
            Synchronize(true);
        }

        private void OnDisable()
        {
            if (_realtimeLight != null)
                _realtimeLight.enabled = false;
        }

        private void OnTransformChildrenChanged()
        {
            _dirty = true;
        }

        private void Initialize()
        {
            if (_initialized && _realtimeLight != null)
                return;

            if (_coneMesh == null)
                _coneMesh = GetComponentInChildren<MeshFilter>();

            if (_coneMesh != null)
                _meshTransform = _coneMesh.transform;

            Transform child = transform.Find("RealtimeLight");

            if (child == null)
            {
                GameObject lightObject =
                    new GameObject("RealtimeLight");

                child = lightObject.transform;
                child.SetParent(transform, false);
            }

            _lightTransform = child;

            _realtimeLight = child.GetComponent<Light>();

            if (_realtimeLight == null)
                _realtimeLight = child.gameObject.AddComponent<Light>();

            _initialized = true;
            _dirty = true;
        }

        // =========================================================
        // FIXED UPDATE
        // Only checks for changes.
        // =========================================================

        private void FixedUpdate()
        {
            if (!_initialized || _realtimeLight == null)
                Initialize();

            if (_coneMesh)
            {
                if (_meshTransform != _coneMesh.transform)
                {
                    _meshTransform = _coneMesh.transform;
                    _dirty = true;
                }

                Mesh currentMesh = _coneMesh.sharedMesh;

                if (currentMesh != _lastSharedMesh)
                    _dirty = true;

                if (_meshTransform)
                {
                    Matrix4x4 currentMeshMatrix =
                        _meshTransform.localToWorldMatrix;

                    if (currentMeshMatrix != _lastMeshMatrix)
                        _dirty = true;
                }
            }

            Matrix4x4 currentRootMatrix =
                transform.localToWorldMatrix;

            if (currentRootMatrix != _lastRootMatrix)
                _dirty = true;

            if (_dirty)
                Synchronize(false);
        }

        // =========================================================
        // MAIN SYNCHRONIZATION
        // =========================================================

        private void Synchronize(bool force)
        {
            if (!_initialized)
                Initialize();

            if (!_realtimeLight)
                return;

            if (!force && !_dirty)
                return;

            // -----------------------------------------------------
            // MESH DIMENSIONS
            // -----------------------------------------------------

            if (_useMeshDimensions &&
                TryGetConeDimensions(
                    out Vector3 apex,
                    out Vector3 direction,
                    out float length,
                    out float radius))
            {
                // Spawn ALWAYS at the LightShaft pivot.
                _lightTransform.position = apex;

                // Orient towards the mesh base.
                _lightTransform.rotation =
                    Quaternion.LookRotation(direction);

                // Synchronize range.
                _lightRange = Mathf.Max(0.01f, length);

                // Automatic angle calculation.
                // Skipped entirely when manual override is enabled.

                if (!_overrideSpotAngle)
                {
                    float angle =
                        2f * Mathf.Atan2(radius, length) *
                        Mathf.Rad2Deg;

                    _overriddenSpotAngle =
                        Mathf.Clamp(angle, 1f, 179f);
                }
            }
            else
            {
                // Keep the pivot as the light origin.
                _lightTransform.position = transform.position;
                _lightTransform.rotation = transform.rotation;
            }

            // -----------------------------------------------------
            // SPOT ANGLE
            // -----------------------------------------------------

            _realtimeLight.spotAngle =
                _overriddenSpotAngle;

            // -----------------------------------------------------
            // LIGHT SETTINGS
            // -----------------------------------------------------

            _realtimeLight.type = _lightType;

            _realtimeLight.intensity = _lightIntensity;
            _realtimeLight.range = _lightRange;

            _realtimeLight.bounceIntensity = _bounceIntensity;

            _realtimeLight.shadows = _enableShadows
                ? _shadowType
                : LightShadows.None;

            _realtimeLight.shadowStrength = _shadowStrength;

            UpdateEmissionColor();

            _realtimeLight.enabled = _enableRealtimeLight;

            // -----------------------------------------------------
            // CACHE
            // -----------------------------------------------------

            _lastRootMatrix =
                transform.localToWorldMatrix;

            if (_meshTransform != null)
            {
                _lastMeshMatrix =
                    _meshTransform.localToWorldMatrix;
            }

            _lastSharedMesh =
                _coneMesh != null ? _coneMesh.sharedMesh : null;

            _dirty = false;
        }

        // =========================================================
        // CONE DIMENSIONS
        //
        // ORIGIN:
        // LightShaft pivot.
        //
        // DIRECTION:
        // Pivot -> Mesh base center.
        //
        // LENGTH:
        // Actual world distance between pivot and base.
        //
        // RADIUS:
        // Maximum transformed mesh radius.
        // =========================================================

        private bool TryGetConeDimensions(
            out Vector3 apex,
            out Vector3 direction,
            out float length,
            out float radius)
        {
            apex = transform.position;
            direction = transform.forward;

            length = 0f;
            radius = 0f;

            if (_coneMesh == null ||
                _coneMesh.sharedMesh == null ||
                _meshTransform == null)
                return false;

            Bounds bounds = _coneMesh.sharedMesh.bounds;

            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;

            Vector3 localBase = center;

            Vector3 radialAxisA;
            Vector3 radialAxisB;

            float radiusA;
            float radiusB;

            // -----------------------------------------------------
            // AXIS
            // -----------------------------------------------------

            switch (_coneAxis)
            {
                case ConeAxis.X:

                    localBase.x = _apexAtPositiveAxis
                        ? bounds.min.x
                        : bounds.max.x;

                    radiusA = extents.y;
                    radiusB = extents.z;

                    radialAxisA = Vector3.up;
                    radialAxisB = Vector3.forward;

                    break;

                case ConeAxis.Y:

                    localBase.y = _apexAtPositiveAxis
                        ? bounds.min.y
                        : bounds.max.y;

                    radiusA = extents.x;
                    radiusB = extents.z;

                    radialAxisA = Vector3.right;
                    radialAxisB = Vector3.forward;

                    break;

                default:

                    localBase.z = _apexAtPositiveAxis
                        ? bounds.min.z
                        : bounds.max.z;

                    radiusA = extents.x;
                    radiusB = extents.y;

                    radialAxisA = Vector3.right;
                    radialAxisB = Vector3.up;

                    break;
            }

            // -----------------------------------------------------
            // SPAWN POINT
            // ALWAYS THE LIGHTSHAFT PIVOT
            // -----------------------------------------------------

            apex = transform.position;

            // -----------------------------------------------------
            // BASE POSITION
            // -----------------------------------------------------

            Vector3 basePosition =
                _meshTransform.TransformPoint(localBase);

            Vector3 axisVector =
                basePosition - apex;

            length = axisVector.magnitude;

            if (length < 0.0001f)
                return false;

            direction = axisVector / length;

            // -----------------------------------------------------
            // BASE RADIUS
            // -----------------------------------------------------

            float scaleA =
                _meshTransform.TransformVector(radialAxisA).magnitude;

            float scaleB =
                _meshTransform.TransformVector(radialAxisB).magnitude;

            radius = Mathf.Max(
                radiusA * scaleA,
                radiusB * scaleB
            );

            return radius > 0.0001f;
        }

        // =========================================================
        // EMISSION COLOR
        // =========================================================

        private void UpdateEmissionColor()
        {
            if (_emissionRenderer == null)
            {
                _realtimeLight.color = _lightColor;
                return;
            }

            _emissionMaterials.Clear();

            _emissionRenderer.GetSharedMaterials(_emissionMaterials);

            if (/* emissionMaterialIndex < 0 ||*/ _emissionMaterialIndex >= _emissionMaterials.Count) // Expression always false ?
            {
                _realtimeLight.color = _lightColor;
                return;
            }

            Material material =
                _emissionMaterials[_emissionMaterialIndex];

            if (material == null ||
                !material.HasProperty(_emissionColorID))
            {
                _realtimeLight.color = _lightColor;
                return;
            }

            _realtimeLight.color =
                material.GetColor(_emissionColorID);
        }

        // =========================================================
        // PUBLIC API
        // =========================================================

        public void UpdateLight()
        {
            _dirty = true;
            Synchronize(true);
        }

        public void SetRealtimeLightEnabled(bool isEnabled)
        {
            _enableRealtimeLight = isEnabled;
            _dirty = true;
            Synchronize(true);
        }

        public void SetIntensity(float intensity)
        {
            _lightIntensity = Mathf.Max(0f, intensity);
            _dirty = true;
            Synchronize(true);
        }

        public void SetColor(Color color)
        {
            _lightColor = color;
            _dirty = true;
            Synchronize(true);
        }

        public void SetRange(float range)
        {
            _lightRange = Mathf.Max(0.01f, range);

            if (!_useMeshDimensions)
            {
                _dirty = true;
                Synchronize(true);
            }
        }

        // ---------------------------------------------------------
        // SPOT ANGLE OVERRIDE
        // ---------------------------------------------------------

        public void SetSpotAngle(float angle)
        {
            _overriddenSpotAngle =
                Mathf.Clamp(angle, 1f, 179f);

            _overrideSpotAngle = true;

            _dirty = true;
            Synchronize(true);
        }

        public void SetSpotAngleOverride(bool isEnabled)
        {
            _overrideSpotAngle = isEnabled;

            _dirty = true;
            Synchronize(true);
        }

        public void RefreshMesh()
        {
            _dirty = true;
            Synchronize(true);
        }

        // =========================================================
        // GETTERS
        // =========================================================

        public float GetMeshLength()
        {
            if (!TryGetConeDimensions(
                out _,
                out _,
                out float length,
                out _))
                return 0f;

            return length;
        }

        public float GetSpotAngle()
        {
            return _overriddenSpotAngle;
        }

        public bool IsSpotAngleOverridden()
        {
            return _overrideSpotAngle;
        }
    }
}
