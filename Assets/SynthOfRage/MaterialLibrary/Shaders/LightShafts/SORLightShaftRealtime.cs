
using UnityEngine;
using System.Collections.Generic;

namespace SynthOfRage.MaterialLibrary.Shaders.LightShafts
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SORLightShaftRealtime : MonoBehaviour
    {
        // =========================================================
        // CONE MESH
        // =========================================================

        [Header("Cone Mesh")]

        [SerializeField]
        private MeshFilter coneMesh;

        [SerializeField]
        private bool useMeshDimensions = true;

        public enum ConeAxis
        {
            X,
            Y,
            Z
        }

        [SerializeField]
        private ConeAxis coneAxis = ConeAxis.Y;

        [Tooltip("True if the cone apex is on the positive local axis.")]
        [SerializeField]
        private bool apexAtPositiveAxis = true;

        // =========================================================
        // REALTIME LIGHT
        // =========================================================

        [Header("Realtime Light")]

        [SerializeField]
        private bool enableRealtimeLight;

        [SerializeField]
        private LightType lightType = LightType.Spot;

        [ColorUsage(true, true)]
        [SerializeField]
        private Color lightColor = Color.white;

        [Min(0)]
        [SerializeField]
        private float lightIntensity = 5f;

        [Min(0.01f)]
        [SerializeField]
        private float lightRange = 20f;

        // =========================================================
        // SPOT ANGLE
        // =========================================================

        [Header("Spot Angle")]

        [Tooltip("Automatically calculate the angle from the mesh.")]
        [SerializeField]
        private bool overrideSpotAngle;

        [Range(1f, 179f)]
        [SerializeField]
        private float overriddenSpotAngle = 60f;

        // =========================================================
        // SHADOWS
        // =========================================================

        [Header("Realtime Shadows")]

        [SerializeField]
        private bool enableShadows;

        [Range(0, 1)]
        [SerializeField]
        private float shadowStrength = 0.8f;

        // =========================================================
        // ADVANCED
        // =========================================================

        [Header("Advanced")]

        [SerializeField]
        private LightShadows shadowType = LightShadows.Soft;

        [SerializeField]
        private float bounceIntensity = 1f;

        // =========================================================
        // EMISSION COLOR SOURCE
        // =========================================================

        [Header("Emission Color Source")]

        [SerializeField]
        private MeshRenderer emissionRenderer;

        [SerializeField, Min(0)]
        private int emissionMaterialIndex;

        private readonly List<Material> emissionMaterials =
            new List<Material>(4);

        private static readonly int _emissionColorID =
            Shader.PropertyToID("_EmissionColor");

        // =========================================================
        // INTERNAL
        // =========================================================

        private Light realtimeLight;

        private Transform lightTransform;
        private Transform meshTransform;

        private bool initialized;
        private bool dirty = true;

        private Matrix4x4 lastRootMatrix;
        private Matrix4x4 lastMeshMatrix;

        private Mesh lastSharedMesh;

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
            lightIntensity = Mathf.Max(0f, lightIntensity);
            lightRange = Mathf.Max(0.01f, lightRange);

            overriddenSpotAngle =
                Mathf.Clamp(overriddenSpotAngle, 1f, 179f);

            Initialize();
            Synchronize(true);
        }

        private void OnDisable()
        {
            if (realtimeLight != null)
                realtimeLight.enabled = false;
        }

        private void OnTransformChildrenChanged()
        {
            dirty = true;
        }

        private void Initialize()
        {
            if (initialized && realtimeLight != null)
                return;

            if (coneMesh == null)
                coneMesh = GetComponentInChildren<MeshFilter>();

            if (coneMesh != null)
                meshTransform = coneMesh.transform;

            Transform child = transform.Find("RealtimeLight");

            if (child == null)
            {
                GameObject lightObject =
                    new GameObject("RealtimeLight");

                child = lightObject.transform;
                child.SetParent(transform, false);
            }

            lightTransform = child;

            realtimeLight = child.GetComponent<Light>();

            if (realtimeLight == null)
                realtimeLight = child.gameObject.AddComponent<Light>();

            initialized = true;
            dirty = true;
        }

        // =========================================================
        // FIXED UPDATE
        // Only checks for changes.
        // =========================================================

        private void FixedUpdate()
        {
            if (!initialized || realtimeLight == null)
                Initialize();

            if (coneMesh != null)
            {
                if (meshTransform != coneMesh.transform)
                {
                    meshTransform = coneMesh.transform;
                    dirty = true;
                }

                Mesh currentMesh = coneMesh.sharedMesh;

                if (currentMesh != lastSharedMesh)
                    dirty = true;

                if (meshTransform != null)
                {
                    Matrix4x4 currentMeshMatrix =
                        meshTransform.localToWorldMatrix;

                    if (currentMeshMatrix != lastMeshMatrix)
                        dirty = true;
                }
            }

            Matrix4x4 currentRootMatrix =
                transform.localToWorldMatrix;

            if (currentRootMatrix != lastRootMatrix)
                dirty = true;

            if (dirty)
                Synchronize(false);
        }

        // =========================================================
        // MAIN SYNCHRONIZATION
        // =========================================================

        private void Synchronize(bool force)
        {
            if (!initialized)
                Initialize();

            if (realtimeLight == null)
                return;

            if (!force && !dirty)
                return;

            // -----------------------------------------------------
            // MESH DIMENSIONS
            // -----------------------------------------------------

            if (useMeshDimensions &&
                TryGetConeDimensions(
                    out Vector3 apex,
                    out Vector3 direction,
                    out float length,
                    out float radius))
            {
                // Spawn ALWAYS at the LightShaft pivot.
                lightTransform.position = apex;

                // Orient towards the mesh base.
                lightTransform.rotation =
                    Quaternion.LookRotation(direction);

                // Synchronize range.
                lightRange = Mathf.Max(0.01f, length);

                // Automatic angle calculation.
                // Skipped entirely when manual override is enabled.

                if (!overrideSpotAngle)
                {
                    float angle =
                        2f * Mathf.Atan2(radius, length) *
                        Mathf.Rad2Deg;

                    overriddenSpotAngle =
                        Mathf.Clamp(angle, 1f, 179f);
                }
            }
            else
            {
                // Keep the pivot as the light origin.
                lightTransform.position = transform.position;
                lightTransform.rotation = transform.rotation;
            }

            // -----------------------------------------------------
            // SPOT ANGLE
            // -----------------------------------------------------

            realtimeLight.spotAngle =
                overriddenSpotAngle;

            // -----------------------------------------------------
            // LIGHT SETTINGS
            // -----------------------------------------------------

            realtimeLight.type = lightType;

            realtimeLight.intensity = lightIntensity;
            realtimeLight.range = lightRange;

            realtimeLight.bounceIntensity = bounceIntensity;

            realtimeLight.shadows = enableShadows
                ? shadowType
                : LightShadows.None;

            realtimeLight.shadowStrength = shadowStrength;

            UpdateEmissionColor();

            realtimeLight.enabled = enableRealtimeLight;

            // -----------------------------------------------------
            // CACHE
            // -----------------------------------------------------

            lastRootMatrix =
                transform.localToWorldMatrix;

            if (meshTransform != null)
            {
                lastMeshMatrix =
                    meshTransform.localToWorldMatrix;
            }

            lastSharedMesh =
                coneMesh != null ? coneMesh.sharedMesh : null;

            dirty = false;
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

            if (coneMesh == null ||
                coneMesh.sharedMesh == null ||
                meshTransform == null)
                return false;

            Bounds bounds = coneMesh.sharedMesh.bounds;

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

            switch (coneAxis)
            {
                case ConeAxis.X:

                    localBase.x = apexAtPositiveAxis
                        ? bounds.min.x
                        : bounds.max.x;

                    radiusA = extents.y;
                    radiusB = extents.z;

                    radialAxisA = Vector3.up;
                    radialAxisB = Vector3.forward;

                    break;

                case ConeAxis.Y:

                    localBase.y = apexAtPositiveAxis
                        ? bounds.min.y
                        : bounds.max.y;

                    radiusA = extents.x;
                    radiusB = extents.z;

                    radialAxisA = Vector3.right;
                    radialAxisB = Vector3.forward;

                    break;

                default:

                    localBase.z = apexAtPositiveAxis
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
                meshTransform.TransformPoint(localBase);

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
                meshTransform.TransformVector(radialAxisA).magnitude;

            float scaleB =
                meshTransform.TransformVector(radialAxisB).magnitude;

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
            if (emissionRenderer == null)
            {
                realtimeLight.color = lightColor;
                return;
            }

            emissionMaterials.Clear();

            emissionRenderer.GetSharedMaterials(emissionMaterials);

            if (/* emissionMaterialIndex < 0 ||*/ emissionMaterialIndex >= emissionMaterials.Count) // Expression always false ?
            {
                realtimeLight.color = lightColor;
                return;
            }

            Material material =
                emissionMaterials[emissionMaterialIndex];

            if (material == null ||
                !material.HasProperty(_emissionColorID))
            {
                realtimeLight.color = lightColor;
                return;
            }

            realtimeLight.color =
                material.GetColor(_emissionColorID);
        }

        // =========================================================
        // PUBLIC API
        // =========================================================

        public void UpdateLight()
        {
            dirty = true;
            Synchronize(true);
        }

        public void SetRealtimeLightEnabled(bool isEnabled)
        {
            enableRealtimeLight = isEnabled;
            dirty = true;
            Synchronize(true);
        }

        public void SetIntensity(float intensity)
        {
            lightIntensity = Mathf.Max(0f, intensity);
            dirty = true;
            Synchronize(true);
        }

        public void SetColor(Color color)
        {
            lightColor = color;
            dirty = true;
            Synchronize(true);
        }

        public void SetRange(float range)
        {
            lightRange = Mathf.Max(0.01f, range);

            if (!useMeshDimensions)
            {
                dirty = true;
                Synchronize(true);
            }
        }

        // ---------------------------------------------------------
        // SPOT ANGLE OVERRIDE
        // ---------------------------------------------------------

        public void SetSpotAngle(float angle)
        {
            overriddenSpotAngle =
                Mathf.Clamp(angle, 1f, 179f);

            overrideSpotAngle = true;

            dirty = true;
            Synchronize(true);
        }

        public void SetSpotAngleOverride(bool isEnabled)
        {
            overrideSpotAngle = isEnabled;

            dirty = true;
            Synchronize(true);
        }

        public void RefreshMesh()
        {
            dirty = true;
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
            return overriddenSpotAngle;
        }

        public bool IsSpotAngleOverridden()
        {
            return overrideSpotAngle;
        }
    }
}
