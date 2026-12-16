using System;
using System.Collections.Generic;
using System.Globalization;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Utilities.Render;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.FX
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class SpriteCrowdGenerator : MonoBehaviour
    {
        [Serializable]
        public class SpriteVariant
        {
            [FormerlySerializedAs("name")] public string Name = "Sprite";
            [FormerlySerializedAs("sprite")] public Sprite Sprite;
            [FormerlySerializedAs("material")] [Tooltip("Material using Custom/SOR/Sprite3D.")]
            public Material Material;
            [FormerlySerializedAs("weight")] [Min(0f)] public float Weight = 1f;
        }

        [Serializable]
        public class ScaleVariation
        {
            [FormerlySerializedAs("name")] public string Name = "Default";
            [FormerlySerializedAs("min")] [Min(0.001f)] public float Min = 1f;
            [FormerlySerializedAs("max")] [Min(0.001f)] public float Max = 1f;
        }

        [Serializable]
        public class ColorVariation
        {
            [FormerlySerializedAs("name")] public string Name = "White";
            [FormerlySerializedAs("color")] public Color Color = Color.white;
            [FormerlySerializedAs("weight")] [Min(0f)] public float Weight = 1f;
        }

        private struct SurfaceTriangle
        {
            public Vector3 A, B, C;
            public Vector3 Normal;
            public float CumulativeArea;
        }

        private struct SpriteInstance
        {
            public Vector3 BasePosition;
            public Vector2 HalfSize;
            public Color Tint;
            public float Phase;
        }

        private struct ChunkKey : IEquatable<ChunkKey>
        {
            public int Variant;
            public Vector3Int Cell;

            public bool Equals(ChunkKey other)
            {
                return Variant == other.Variant && Cell.Equals(other.Cell);
            }

            public override bool Equals(object obj)
            {
                return obj is ChunkKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Variant;
                    hash = hash * 397 ^ Cell.x;
                    hash = hash * 397 ^ Cell.y;
                    hash = hash * 397 ^ Cell.z;
                    return hash;
                }
            }
        }

        private sealed class CrowdChunk
        {
            public int VariantIndex;
            public Vector3Int Cell; // TODO: Unused ?

            public readonly List<SpriteInstance> Instances =
                new List<SpriteInstance>(64);

            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Vector3[] Vertices;

            public Bounds LocalBounds;
            public Bounds CellBounds;

            public bool WasVisible;
            public bool VerticesInitialized; // TODO: Unused ?
        }

        [FormerlySerializedAs("instanceCount")]
        [Header("Distribution")]
        [SerializeField, Min(0)] private int _instanceCount = 1000;
        [FormerlySerializedAs("seed")] [SerializeField] private int _seed = 12345;
        [FormerlySerializedAs("chunkSize")] [SerializeField, Min(0.25f)] private float _chunkSize = 8f;
        [FormerlySerializedAs("surfaceOffset")] [SerializeField, Min(0f)] private float _surfaceOffset = 0.005f;
        [FormerlySerializedAs("regenerateOnEnable")] [SerializeField] private bool _regenerateOnEnable = true;

        [FormerlySerializedAs("sprites")]
        [Header("Sprite Library")]
        [SerializeField] private List<SpriteVariant> _sprites =
            new List<SpriteVariant>();

        [FormerlySerializedAs("scales")]
        [Header("Scale Variations")]
        [SerializeField] private List<ScaleVariation> _scales =
            new List<ScaleVariation>
            {
                new ScaleVariation { Name = "Small", Min = 0.75f, Max = 0.9f },
                new ScaleVariation { Name = "Medium", Min = 0.9f, Max = 1.1f },
                new ScaleVariation { Name = "Large", Min = 1.1f, Max = 1.3f }
            };

        [FormerlySerializedAs("colors")]
        [Header("Color Variations")]
        [SerializeField] private List<ColorVariation> _colors =
            new List<ColorVariation>
            {
                new ColorVariation
                {
                    Name = "Natural",
                    Color = Color.white,
                    Weight = 1f
                },
                new ColorVariation
                {
                    Name = "Light",
                    Color = new Color(0.9f, 1f, 0.88f, 1f),
                    Weight = 1f
                },
                new ColorVariation
                {
                    Name = "Warm",
                    Color = new Color(1f, 0.9f, 0.75f, 1f),
                    Weight = 1f
                }
            };

        [FormerlySerializedAs("breathingEnabled")]
        [Header("Breathing")]
        [SerializeField] private bool _breathingEnabled = true;
        [FormerlySerializedAs("breathingIntensity")] [SerializeField, Range(0f, 0.2f)] private float _breathingIntensity = 0.035f;
        [FormerlySerializedAs("breathingSpeed")] [SerializeField, Range(0f, 10f)] private float _breathingSpeed = 1.8f;
        [FormerlySerializedAs("breathingDirection")] [SerializeField] private Vector3 _breathingDirection = new Vector3(0f, 1f, 0f);
        [FormerlySerializedAs("randomizeBreathingPhase")] [SerializeField] private bool _randomizeBreathingPhase = true;

        [FormerlySerializedAs("targetCamera")]
        [Header("Billboard")]
        [SerializeField] private Camera _targetCamera;
        [FormerlySerializedAs("billboard")] [SerializeField] private bool _billboard = true;
        [FormerlySerializedAs("useCameraRoll")] [SerializeField] private bool _useCameraRoll = true;
        [FormerlySerializedAs("useWorldUpWhenNoCameraRoll")] [SerializeField] private bool _useWorldUpWhenNoCameraRoll = true;

        [FormerlySerializedAs("billboardUpdateThreshold")]
        [Tooltip("Minimum angular change required before rebuilding billboard geometry.")]
        [SerializeField, Range(0f, 1f)]
        private float _billboardUpdateThreshold = 0.999999f;

        [FormerlySerializedAs("frustumCulling")]
        [Header("Culling")]
        [SerializeField] private bool _frustumCulling = true;
        [FormerlySerializedAs("maxVisibleDistance")] [SerializeField, Min(0f)] private float _maxVisibleDistance;

        [FormerlySerializedAs("cullingBoundsPadding")]
        [Tooltip("Additional local-space padding around each chunk's geometry bounds.")]
        [SerializeField, Min(0f)] private float _cullingBoundsPadding = 0.25f;

        [FormerlySerializedAs("distanceCulling")]
        [Tooltip("Enable distance culling even when frustum culling is disabled.")]
        [SerializeField] private bool _distanceCulling = true;

        [FormerlySerializedAs("crowdOutlineEnabled")]
        [Header("Sprite3D Outline")]
        [SerializeField] private bool _crowdOutlineEnabled = true;
        [FormerlySerializedAs("crowdAffectOtherOutlines")] [SerializeField] private bool _crowdAffectOtherOutlines = true;

        [FormerlySerializedAs("drawChunkBounds")]
        [Header("Debug - Chunk Gizmos")]
        [SerializeField] private bool _drawChunkBounds = true;
        [FormerlySerializedAs("drawChunkBoundsOnlyWhenSelected")] [SerializeField] private bool _drawChunkBoundsOnlyWhenSelected = true;
        [FormerlySerializedAs("drawCellBounds")] [SerializeField] private bool _drawCellBounds = true;
        [FormerlySerializedAs("drawGeometryBounds")] [SerializeField] private bool _drawGeometryBounds;

        [FormerlySerializedAs("visibleChunkColor")] [SerializeField] private Color _visibleChunkColor =
            new Color(0.1f, 1f, 0.2f, 0.9f);

        [FormerlySerializedAs("hiddenChunkColor")] [SerializeField] private Color _hiddenChunkColor =
            new Color(1f, 0.35f, 0.1f, 0.9f);

        [FormerlySerializedAs("geometryBoundsColor")] [SerializeField] private Color _geometryBoundsColor =
            new Color(0.2f, 0.7f, 1f, 0.8f);

        [FormerlySerializedAs("chunkCenterColor")] [SerializeField] private Color _chunkCenterColor = Color.white;

        [FormerlySerializedAs("generatedRootName")]
        [Header("Generated Objects")]
        [SerializeField] private string _generatedRootName = "__GeneratedSpriteCrowd";

        private readonly List<CrowdChunk> _chunks = new List<CrowdChunk>(32);
        private readonly Dictionary<ChunkKey, CrowdChunk> _chunkLookup =
            new Dictionary<ChunkKey, CrowdChunk>(32);

        private readonly Plane[] _frustumPlanes = new Plane[6];
        private MaterialPropertyBlock _propertyBlock;

        private Transform _generatedRoot;

        private SurfaceTriangle[] _surfaceTriangles;
        private float _totalSurfaceArea;
        private bool _isGenerating;

        private float _generatedChunkSize = -1f;
        private int _generatedInstanceCount = -1;
        private int _generatedSeed = int.MinValue;

        private Camera _cachedCamera;
        private Camera _lastResolvedCamera;

        private Vector3 _lastRightLocal;
        private Vector3 _lastUpLocal;
        private bool _billboardAxesInitialized;

        private bool _propertiesInitialized;
        private bool _lastBreathingEnabled;
        private float _lastBreathingIntensity = -1f;
        private float _lastBreathingSpeed = -1f;
        private Vector3 _lastBreathingDirection;

#if UNITY_EDITOR
        private bool _regenerationScheduled;

        private void OnEnableEditorCleanup()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        private void OnDisableEditorCleanup()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.delayCall -= DelayedRegenerate;
            _regenerationScheduled = false;
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                ClearGeneratedImmediate();
        }

        private void DelayedRegenerate()
        {
            _regenerationScheduled = false;

            if (this == null || !isActiveAndEnabled || Application.isPlaying)
                return;

            if (_generatedRoot == null && transform.Find(_generatedRootName) == null)
                return;

            Regenerate();
        }
#endif

        private static readonly int _mainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int _colorId = Shader.PropertyToID("_Color");
        private static readonly int _breathingEnabledId = Shader.PropertyToID("_BreathingEnabled");
        private static readonly int _breathingIntensityId = Shader.PropertyToID("_BreathingIntensity");
        private static readonly int _breathingSpeedId = Shader.PropertyToID("_BreathingSpeed");
        private static readonly int _breathingDirectionId = Shader.PropertyToID("_BreathingDirection");

        // ------------------------------------------------------------
        // LIFECYCLE
        // ------------------------------------------------------------

        private void OnEnable()
        {
#if UNITY_EDITOR
            OnEnableEditorCleanup();
#endif
            _cachedCamera = _targetCamera;
            _lastResolvedCamera = null;
            _billboardAxesInitialized = false;

            if (_regenerateOnEnable)
                Regenerate();
        }

        private void OnValidate()
        {
            _chunkSize = Mathf.Max(0.25f, _chunkSize);
            _cullingBoundsPadding = Mathf.Max(0f, _cullingBoundsPadding);
            _instanceCount = Mathf.Max(0, _instanceCount);
            _billboardUpdateThreshold = Mathf.Clamp01(_billboardUpdateThreshold);

            _cachedCamera = _targetCamera;
            _lastResolvedCamera = null;
            _billboardAxesInitialized = false;

#if UNITY_EDITOR
            if (!Application.isPlaying &&
                !_isGenerating &&
                (_generatedRoot != null || transform.Find(_generatedRootName) != null) &&
                (!Mathf.Approximately(_chunkSize, _generatedChunkSize) ||
                 _instanceCount != _generatedInstanceCount ||
                 _seed != _generatedSeed))
            {
                if (!_regenerationScheduled)
                {
                    _regenerationScheduled = true;
                    EditorApplication.delayCall += DelayedRegenerate;
                }
            }
#endif

            UpdateAllChunkProperties();
            RecalculateAllChunkBounds();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            OnDisableEditorCleanup();
#endif
            ClearGeneratedImmediate();
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            OnDisableEditorCleanup();
#endif
            ClearGeneratedImmediate();
        }

        private void Awake()
        {
            if (_propertyBlock == null)
                _propertyBlock = new MaterialPropertyBlock();

            // Conserve ici le reste de ton Awake existant.
        }

/*
        private void EnsurePropertyBlock()
        {
            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();
        }
*/


        // ------------------------------------------------------------
        // MAIN UPDATE
        // ------------------------------------------------------------

        private void LateUpdate()
        {
            if (_isGenerating || _chunks.Count == 0)
                return;

            Camera cam = ResolveCamera();

            GetBillboardLocalAxes(cam, out Vector3 rightLocal, out Vector3 upLocal);

            if (HasBillboardChanged(rightLocal, upLocal))
            {
                for (int i = 0; i < _chunks.Count; i++)
                {
                    CrowdChunk chunk = _chunks[i];

                    if (chunk == null || !chunk.Mesh)
                        continue;
                    if (!chunk.Renderer)
                        continue;

                    UpdateChunkVertices(chunk, rightLocal, upLocal);
                    chunk.VerticesInitialized = true;
                }

                _lastRightLocal = rightLocal;
                _lastUpLocal = upLocal;
                _billboardAxesInitialized = true;
            }

            if (!Application.isPlaying)
                return;

            bool canFrustumCull = _frustumCulling && cam;
            bool canDistanceCull = _distanceCulling && _maxVisibleDistance > 0f;
            bool cullingActive = canFrustumCull || canDistanceCull;

            if (!cullingActive)
            {
                EnableAllChunkRenderers();
                return;
            }

            if (canFrustumCull)
                GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);

            Vector3 cameraPosition = cam
                ? cam.transform.position
                : transform.position;

            float maxDistanceSqr = _maxVisibleDistance * _maxVisibleDistance;
            Matrix4x4 localToWorld = transform.localToWorldMatrix;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || !chunk.Renderer || !chunk.Mesh)
                    continue;

                Bounds worldBounds = TransformBounds(localToWorld, chunk.LocalBounds);

                bool visible = true;

                if (canFrustumCull)
                    visible = GeometryUtility.TestPlanesAABB(_frustumPlanes, worldBounds);

                if (visible && canDistanceCull)
                {
                    Vector3 closestPoint = worldBounds.ClosestPoint(cameraPosition);
                    visible = (closestPoint - cameraPosition).sqrMagnitude <= maxDistanceSqr;
                }

                if (chunk.Renderer.enabled != visible)
                    chunk.Renderer.enabled = visible;

                chunk.WasVisible = visible;
            }
        }

        private void EnableAllChunkRenderers()
        {
            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || chunk.Renderer == null)
                    continue;

                if (!chunk.Renderer.enabled)
                    chunk.Renderer.enabled = true;

                chunk.WasVisible = true;
            }
        }

        // ------------------------------------------------------------
        // CAMERA
        // ------------------------------------------------------------

        private Camera ResolveCamera()
        {
            if (_targetCamera != null)
            {
                _cachedCamera = _targetCamera;
                _lastResolvedCamera = _targetCamera;
                return _targetCamera;
            }

            if (_cachedCamera != null && _cachedCamera.isActiveAndEnabled)
                return _cachedCamera;

            if (_lastResolvedCamera != null && !_lastResolvedCamera.isActiveAndEnabled)
                _lastResolvedCamera = null;

            if (_lastResolvedCamera == null)
            {
                _lastResolvedCamera = Camera.main;
                _cachedCamera = _lastResolvedCamera;
            }

            return _cachedCamera;
        }

        private void GetBillboardWorldAxes(
            Camera cam,
            out Vector3 right,
            out Vector3 up)
        {
            if (!_billboard || cam == null)
            {
                right = transform.right;
                up = transform.up;
                return;
            }

            if (_useCameraRoll)
            {
                right = cam.transform.right;
                up = cam.transform.up;
                return;
            }

            Vector3 forward = cam.transform.forward;
            Vector3 referenceUp = _useWorldUpWhenNoCameraRoll
                ? Vector3.up
                : transform.up;

            right = Vector3.Cross(referenceUp, forward);

            if (right.sqrMagnitude < 0.000001f)
                right = cam.transform.right;
            else
                right.Normalize();

            up = Vector3.Cross(forward, right).normalized;
        }

        private void GetBillboardLocalAxes(
            Camera cam,
            out Vector3 rightLocal,
            out Vector3 upLocal)
        {
            GetBillboardWorldAxes(cam, out Vector3 rightWorld, out Vector3 upWorld);

            rightLocal = transform.InverseTransformVector(rightWorld);
            upLocal = transform.InverseTransformVector(upWorld);

            if (rightLocal.sqrMagnitude < 0.000001f)
                rightLocal = Vector3.right;

            if (upLocal.sqrMagnitude < 0.000001f)
                upLocal = Vector3.up;
        }

        private bool HasBillboardChanged(Vector3 right, Vector3 up)
        {
            if (!_billboardAxesInitialized)
                return true;

            float threshold = _billboardUpdateThreshold;

            return Vector3.Dot(_lastRightLocal.normalized, right.normalized) < threshold ||
                   Vector3.Dot(_lastUpLocal.normalized, up.normalized) < threshold;
        }

        // ------------------------------------------------------------
        // BILLBOARD GEOMETRY
        // ------------------------------------------------------------

        private void UpdateChunkVertices(CrowdChunk chunk, Vector3 right, Vector3 up)
        {
            if (chunk.Vertices == null ||
                chunk.Mesh == null ||
                chunk.Vertices.Length != chunk.Instances.Count * 4)
                return;

            int vertex = 0;

            for (int i = 0; i < chunk.Instances.Count; i++)
            {
                SpriteInstance instance = chunk.Instances[i];

                float halfWidth = instance.HalfSize.x;
                float height = instance.HalfSize.y;

                Vector3 left = instance.BasePosition - right * halfWidth;
                Vector3 rightBase = instance.BasePosition + right * halfWidth;

                chunk.Vertices[vertex++] = left;
                chunk.Vertices[vertex++] = left + up * height;
                chunk.Vertices[vertex++] = rightBase + up * height;
                chunk.Vertices[vertex++] = rightBase;
            }

            chunk.Mesh.SetVertices(chunk.Vertices);
        }

        // ------------------------------------------------------------
        // MATERIAL PROPERTIES
        // ------------------------------------------------------------

        private bool ArePropertiesDirty()
        {
            return !_propertiesInitialized ||
                   _lastBreathingEnabled != _breathingEnabled ||
                   !Mathf.Approximately(_lastBreathingIntensity, _breathingIntensity) ||
                   !Mathf.Approximately(_lastBreathingSpeed, _breathingSpeed) ||
                   _lastBreathingDirection != _breathingDirection;
        }

        private void UpdateAllChunkProperties()
        {
            if (_chunks == null || _chunks.Count == 0 || !ArePropertiesDirty())
                return;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || chunk.Renderer == null)
                    continue;

                chunk.Renderer.GetPropertyBlock(_propertyBlock);
                ApplyBreathingProperties(_propertyBlock);
                chunk.Renderer.SetPropertyBlock(_propertyBlock);
            }

            _lastBreathingEnabled = _breathingEnabled;
            _lastBreathingIntensity = _breathingIntensity;
            _lastBreathingSpeed = _breathingSpeed;
            _lastBreathingDirection = _breathingDirection;
            _propertiesInitialized = true;
        }

        private void ApplyBreathingProperties(MaterialPropertyBlock block)
        {
            if (block == null)
                return;

            block.SetFloat(_breathingEnabledId, _breathingEnabled ? 1f : 0f);
            block.SetFloat(_breathingIntensityId, _breathingIntensity);
            block.SetFloat(_breathingSpeedId, _breathingSpeed);
            block.SetVector(
                _breathingDirectionId,
                new Vector4(
                    _breathingDirection.x,
                    _breathingDirection.y,
                    _breathingDirection.z,
                    0f
                )
            );
        }

        // ------------------------------------------------------------
        // CULLING BOUNDS
        // ------------------------------------------------------------

        private void RecalculateAllChunkBounds()
        {
            if (_chunks == null)
                return;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || chunk.Instances.Count == 0)
                    continue;

                RecalculateChunkBounds(chunk);
            }
        }

        private void RecalculateChunkBounds(CrowdChunk chunk)
        {
            if (chunk == null || chunk.Instances == null || chunk.Instances.Count == 0)
                return;

            float maxBreathingAxis = Mathf.Max(
                Mathf.Abs(_breathingDirection.x),
                Mathf.Abs(_breathingDirection.y),
                Mathf.Abs(_breathingDirection.z)
            );

            Bounds bounds = new Bounds(chunk.Instances[0].BasePosition, Vector3.zero);

            for (int i = 0; i < chunk.Instances.Count; i++)
            {
                SpriteInstance instance = chunk.Instances[i];

                float radius = Mathf.Sqrt(
                    instance.HalfSize.x * instance.HalfSize.x +
                    instance.HalfSize.y * instance.HalfSize.y
                );

                if (_breathingEnabled)
                    radius += radius * _breathingIntensity * maxBreathingAxis;

                radius += _cullingBoundsPadding;

                Bounds spriteBounds = new Bounds(
                    instance.BasePosition,
                    Vector3.one * radius * 2f
                );

                bounds.Encapsulate(spriteBounds);
            }

            chunk.LocalBounds = bounds;

            if (chunk.Mesh != null)
                chunk.Mesh.bounds = bounds;

            if (chunk.Renderer != null)
                chunk.Renderer.localBounds = bounds;
        }

        private static Bounds TransformBounds(Matrix4x4 matrix, Bounds localBounds)
        {
            Vector3 center = matrix.MultiplyPoint3x4(localBounds.center);
            Vector3 extents = localBounds.extents;

            Vector3 axisX = matrix.MultiplyVector(new Vector3(extents.x, 0f, 0f));
            Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, extents.y, 0f));
            Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, extents.z));

            Vector3 worldExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z)
            );

            return new Bounds(center, worldExtents * 2f);
        }

        // ------------------------------------------------------------
        // GIZMOS
        // ------------------------------------------------------------

        private void OnDrawGizmos()
        {
            if (!_drawChunkBounds || _drawChunkBoundsOnlyWhenSelected)
                return;

            DrawChunkGizmos();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_drawChunkBounds || !_drawChunkBoundsOnlyWhenSelected)
                return;

            DrawChunkGizmos();
        }

        private void DrawChunkGizmos()
        {
            if (_chunks == null || _chunks.Count == 0)
                return;

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;

            Gizmos.matrix = transform.localToWorldMatrix;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null)
                    continue;

                bool visible = !Application.isPlaying || chunk.WasVisible;

                if (_drawCellBounds)
                {
                    Gizmos.color = visible ? _visibleChunkColor : _hiddenChunkColor;
                    Gizmos.DrawWireCube(chunk.CellBounds.center, chunk.CellBounds.size);
                }

                if (_drawGeometryBounds)
                {
                    Gizmos.color = _geometryBoundsColor;
                    Gizmos.DrawWireCube(chunk.LocalBounds.center, chunk.LocalBounds.size);
                }

                Gizmos.color = _chunkCenterColor;
                Gizmos.DrawSphere(chunk.CellBounds.center, 0.06f);
            }

            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }

        // ------------------------------------------------------------
        // OUTLINES
        // ------------------------------------------------------------

        public void SetCrowdOutlineEnabled(bool on)
        {
            _crowdOutlineEnabled = on;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || chunk.Renderer == null)
                    continue;

                Sprite3DOutlineToggle toggle =
                    chunk.Renderer.GetComponent<Sprite3DOutlineToggle>();

                if (toggle == null)
                    continue;

                TryConfigureOutline(toggle, on, _crowdAffectOtherOutlines);
            }
        }

        public void EnableCrowdOutline() => SetCrowdOutlineEnabled(true);
        public void DisableCrowdOutline() => SetCrowdOutlineEnabled(false);

        public void SetCrowdAffectOtherOutlines(bool on)
        {
            _crowdAffectOtherOutlines = on;

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk == null || chunk.Renderer == null)
                    continue;

                Sprite3DOutlineToggle toggle =
                    chunk.Renderer.GetComponent<Sprite3DOutlineToggle>();

                if (toggle == null)
                    continue;

                TryConfigureOutline(toggle, _crowdOutlineEnabled, on);
            }
        }

        private void TryConfigureOutline(
            Sprite3DOutlineToggle toggle,
            bool outlineEnabled,
            bool affectOtherOutlines)
        {
            if (toggle == null)
                return;

            try
            {
                toggle.SetAffectOtherOutlines(affectOtherOutlines);
                toggle.SetOutlineEnabled(outlineEnabled);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning(
                    "[SpriteCrowdGenerator] Sprite3DOutlineToggle configuration failed. " +
                    "The crowd chunk will be kept alive.\n" + exception,
                    toggle
                );
            }
        }

        // ------------------------------------------------------------
        // GENERATION
        // ------------------------------------------------------------

        [ContextMenu("Regenerate Crowd")]
        public void Regenerate()
        {
            if (_isGenerating)
                return;

            _isGenerating = true;

            try
            {
                ClearGeneratedInternal();

                MeshFilter sourceFilter = GetComponent<MeshFilter>();
                Mesh surface = sourceFilter != null ? sourceFilter.sharedMesh : null;

                if (surface == null)
                {
                    UnityEngine.Debug.LogWarning(
                        "[SpriteCrowdGenerator] No source mesh assigned to the MeshFilter.",
                        this
                    );
                    return;
                }

                if (_instanceCount <= 0 || !HasValidVariant())
                {
                    UnityEngine.Debug.LogWarning(
                        "[SpriteCrowdGenerator] No instances to generate or no valid sprite variant.",
                        this
                    );
                    return;
                }

                if (!BuildSurfaceTriangleCache(surface))
                {
                    UnityEngine.Debug.LogWarning(
                        "[SpriteCrowdGenerator] The source mesh contains no valid triangle surface.",
                        this
                    );
                    return;
                }

                EnsureGeneratedRoot();

                if (_generatedRoot == null)
                {
                    UnityEngine.Debug.LogError(
                        "[SpriteCrowdGenerator] Could not create the generated root.",
                        this
                    );
                    return;
                }

                System.Random random = new System.Random(_seed);
                float safeChunkSize = Mathf.Max(0.25f, _chunkSize);

                Matrix4x4 normalMatrix =
                    transform.localToWorldMatrix.inverse.transpose;

                for (int i = 0; i < _instanceCount; i++)
                {
                    Vector3 localPosition;
                    Vector3 worldNormal;

                    SampleSurface(
                        random,
                        normalMatrix,
                        out localPosition,
                        out worldNormal
                    );

                    int variantIndex = PickSpriteIndex(random);

                    if (variantIndex < 0 || variantIndex >= _sprites.Count)
                        continue;

                    SpriteVariant variant = _sprites[variantIndex];

                    if (!IsValidVariant(variant))
                        continue;

                    float scale = PickScale(random);

                    float pixelsPerUnit = Mathf.Max(
                        0.0001f,
                        variant.Sprite.pixelsPerUnit
                    );

                    float width = variant.Sprite.rect.width / pixelsPerUnit * scale;
                    float height = variant.Sprite.rect.height / pixelsPerUnit * scale;

                    Vector3 worldPosition = transform.TransformPoint(localPosition);
                    worldPosition += worldNormal * _surfaceOffset;
                    localPosition = transform.InverseTransformPoint(worldPosition);

                    Vector3Int cell = new Vector3Int(
                        Mathf.FloorToInt(localPosition.x / safeChunkSize),
                        Mathf.FloorToInt(localPosition.y / safeChunkSize),
                        Mathf.FloorToInt(localPosition.z / safeChunkSize)
                    );

                    ChunkKey key = new ChunkKey
                    {
                        Variant = variantIndex,
                        Cell = cell
                    };

                    if (!_chunkLookup.TryGetValue(key, out CrowdChunk chunk))
                    {
                        chunk = CreateChunk(variantIndex, cell, safeChunkSize);

                        if (chunk == null)
                            continue;

                        _chunkLookup.Add(key, chunk);
                        _chunks.Add(chunk);
                    }

                    if (chunk == null)
                        continue;

                    chunk.Instances.Add(new SpriteInstance
                    {
                        BasePosition = localPosition,
                        HalfSize = new Vector2(width * 0.5f, height),
                        Tint = PickColor(random),
                        Phase = _randomizeBreathingPhase
                            ? (float)random.NextDouble() * Mathf.PI * 2f
                            : 0f
                    });
                }

                for (int i = 0; i < _chunks.Count; i++)
                {
                    CrowdChunk chunk = _chunks[i];

                    if (chunk != null && chunk.Instances.Count > 0)
                        BuildChunkMesh(chunk);
                }

                _generatedChunkSize = _chunkSize;
                _generatedInstanceCount = _instanceCount;
                _generatedSeed = _seed;

                _billboardAxesInitialized = false;
                _propertiesInitialized = false;

                Log.Info(
                    "Generation complete.\n" +
                    "Instances: " + GetGeneratedInstanceCount() + "\n" +
                    "Chunks: " + _chunks.Count + "\n" +
                    "Chunk Size: " + safeChunkSize + "\n" +
                    "Average instances/chunk: " +
                    (_chunks.Count > 0 ? (GetGeneratedInstanceCount() / (float)_chunks.Count).ToString("F1", CultureInfo.InvariantCulture) : "0")
                );
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception, this);
                ClearGeneratedInternal();
            }
            finally
            {
                _surfaceTriangles = null;
                _totalSurfaceArea = 0f;
                _isGenerating = false;
            }
        }

        private static bool IsValidVariant(SpriteVariant variant)
        {
            return variant != null &&
                   variant.Sprite != null &&
                   variant.Material != null &&
                   variant.Sprite.texture != null;
        }

        private void EnsureGeneratedRoot()
        {
            if (_generatedRoot != null)
                return;

            Transform existing = transform.Find(_generatedRootName);

            if (existing != null)
            {
                _generatedRoot = existing;
            }
            else
            {
                GameObject rootObject = new GameObject(_generatedRootName);
                rootObject.hideFlags = HideFlags.None;
                rootObject.layer = gameObject.layer;

                _generatedRoot = rootObject.transform;
                _generatedRoot.SetParent(transform, false);
            }

            if (_generatedRoot == null)
                return;

            _generatedRoot.localPosition = Vector3.zero;
            _generatedRoot.localRotation = Quaternion.identity;
            _generatedRoot.localScale = Vector3.one;
            _generatedRoot.gameObject.layer = gameObject.layer;
        }

        private CrowdChunk CreateChunk(
            int variantIndex,
            Vector3Int cell,
            float cellSize)
        {
            if (_sprites == null ||
                variantIndex < 0 ||
                variantIndex >= _sprites.Count)
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] Invalid sprite variant index: " + variantIndex,
                    this
                );
                return null;
            }

            SpriteVariant variant = _sprites[variantIndex];

            if (!IsValidVariant(variant))
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] Invalid sprite or material at variant index " +
                    variantIndex,
                    this
                );
                return null;
            }

            EnsureGeneratedRoot();

            if (_generatedRoot == null)
            {
                UnityEngine.Debug.LogError("[SpriteCrowdGenerator] Generated root unavailable.", this);
                return null;
            }

            GameObject go = null;
            Mesh mesh = null;

            string chunkName =
                "Crowd_" + (string.IsNullOrEmpty(variant.Name) ? variantIndex.ToString() : variant.Name) +
                "_" + cell.x + "_" + cell.y + "_" + cell.z;

            string stage = "Starting chunk creation";

            try
            {
                stage = "Creating GameObject";

                go = new GameObject(chunkName);
                go.layer = gameObject.layer;
                go.hideFlags = HideFlags.None;

                stage = "Parenting chunk";

                Transform chunkTransform = go.transform;
                chunkTransform.SetParent(_generatedRoot, false);
                chunkTransform.localPosition = Vector3.zero;
                chunkTransform.localRotation = Quaternion.identity;
                chunkTransform.localScale = Vector3.one;

                stage = "Adding MeshFilter and MeshRenderer";

                MeshFilter filter = go.AddComponent<MeshFilter>();
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();

                if (filter == null || renderer == null)
                    throw new InvalidOperationException(
                        "MeshFilter or MeshRenderer creation failed."
                    );

                stage = "Assigning material";

                renderer.sharedMaterial = variant.Material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                stage = "Creating chunk MaterialPropertyBlock";
                MaterialPropertyBlock chunkProperties = new();

                if (chunkProperties == null)
                    throw new InvalidOperationException(
                        "Could not create MaterialPropertyBlock."
                    );

                stage = "Reading sprite texture";

                Sprite chunkSprite = variant.Sprite;

                if (chunkSprite == null)
                    throw new InvalidOperationException("Variant sprite became null.");

                Texture chunkTexture = chunkSprite.texture;

                if (chunkTexture == null)
                    throw new InvalidOperationException(
                        "Sprite texture is null: " + chunkSprite.name
                    );

                stage = "Setting MainTex";
                chunkProperties.SetTexture(_mainTexId, chunkTexture);

                stage = "Setting Color";
                chunkProperties.SetColor(_colorId, Color.white);

                stage = "Applying breathing properties";
                ApplyBreathingProperties(chunkProperties);

                stage = "Applying renderer property block";

                if (renderer == null)
                    throw new InvalidOperationException("MeshRenderer is null.");

                renderer.SetPropertyBlock(chunkProperties);

                // Outline setup is isolated: it must never invalidate a chunk.
                stage = "Adding Sprite3DOutlineToggle";

                try
                {
                    Sprite3DOutlineToggle outlineToggle =
                        go.AddComponent<Sprite3DOutlineToggle>();

                    if (outlineToggle != null)
                        TryConfigureOutline(
                            outlineToggle,
                            _crowdOutlineEnabled,
                            _crowdAffectOtherOutlines
                        );
                }
                catch (Exception outlineException)
                {
                    UnityEngine.Debug.LogWarning(
                        "[SpriteCrowdGenerator] Could not initialize outline component for " +
                        chunkName + ". Chunk creation will continue.\n" + outlineException,
                        this
                    );
                }

                stage = "Calculating cell bounds";

                float safeCellSize = Mathf.Max(0.25f, cellSize);

                Vector3 cellMin = new Vector3(
                    cell.x * safeCellSize,
                    cell.y * safeCellSize,
                    cell.z * safeCellSize
                );

                Bounds cellBounds = new Bounds(
                    cellMin + Vector3.one * (safeCellSize * 0.5f),
                    Vector3.one * safeCellSize
                );

                stage = "Creating mesh";

                mesh = new Mesh
                {
                    name = chunkName + "_Mesh",
                    indexFormat = IndexFormat.UInt32,
                    hideFlags = HideFlags.None
                };

                filter.sharedMesh = mesh;

                return new CrowdChunk
                {
                    VariantIndex = variantIndex,
                    Cell = cell,
                    CellBounds = cellBounds,
                    Mesh = mesh,
                    Renderer = renderer,
                    WasVisible = true
                };
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] CHUNK CREATION FAILED\n" +
                    "Stage: " + stage + "\n" +
                    "Variant: " + (variant.Name) + "\n" +
                    "Cell: " + cell + "\n" +
                    exception,
                    this
                );

                DestroyGeneratedObject(mesh);
                DestroyGeneratedObject(go);

                return null;
            }
        }

        private void BuildChunkMesh(CrowdChunk chunk)
        {
            if (chunk == null ||
                chunk.Mesh == null ||
                chunk.Renderer == null ||
                chunk.Instances == null ||
                chunk.Instances.Count == 0)
                return;

            if (_sprites == null ||
                chunk.VariantIndex < 0 ||
                chunk.VariantIndex >= _sprites.Count)
                return;

            SpriteVariant variant = _sprites[chunk.VariantIndex];

            if (!IsValidVariant(variant))
                return;

            Sprite sprite = variant.Sprite;
            Texture texture = sprite.texture;

            if (texture == null || texture.width <= 0 || texture.height <= 0)
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] Invalid texture for sprite: " + sprite.name,
                    this
                );
                return;
            }

            Rect rect;

            try
            {
                rect = sprite.textureRect;
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] Could not read textureRect for sprite: " +
                    sprite.name + "\n" + exception,
                    this
                );
                return;
            }

            int count = chunk.Instances.Count;
            int vertexCount = count * 4;

            Vector3[] vertices = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];
            List<Vector4> breathingData = new List<Vector4>(vertexCount);
            Color[] vertexColors = new Color[vertexCount];
            int[] indices = new int[count * 6];

            float u0 = rect.xMin / texture.width;
            float u1 = rect.xMax / texture.width;
            float v0 = rect.yMin / texture.height;
            float v1 = rect.yMax / texture.height;

            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                int t = i * 6;

                SpriteInstance instance = chunk.Instances[i];

                vertices[v] = instance.BasePosition;
                vertices[v + 1] = instance.BasePosition;
                vertices[v + 2] = instance.BasePosition;
                vertices[v + 3] = instance.BasePosition;

                uvs[v] = new Vector2(u0, v0);
                uvs[v + 1] = new Vector2(u0, v1);
                uvs[v + 2] = new Vector2(u1, v1);
                uvs[v + 3] = new Vector2(u1, v0);

                vertexColors[v] = instance.Tint;
                vertexColors[v + 1] = instance.Tint;
                vertexColors[v + 2] = instance.Tint;
                vertexColors[v + 3] = instance.Tint;

                Vector4 spriteBreathingData = new Vector4(
                    instance.BasePosition.x,
                    instance.BasePosition.y,
                    instance.BasePosition.z,
                    instance.Phase
                );

                breathingData.Add(spriteBreathingData);
                breathingData.Add(spriteBreathingData);
                breathingData.Add(spriteBreathingData);
                breathingData.Add(spriteBreathingData);

                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }

            chunk.Vertices = vertices;

            chunk.Mesh.Clear();
            chunk.Mesh.indexFormat = IndexFormat.UInt32;
            chunk.Mesh.vertices = vertices;
            chunk.Mesh.uv = uvs;
            chunk.Mesh.SetUVs(1, breathingData);
            chunk.Mesh.colors = vertexColors;

            chunk.Mesh.SetIndices(
                indices,
                MeshTopology.Triangles,
                0,
                false
            );

            chunk.Mesh.MarkDynamic();

            MeshFilter filter = chunk.Renderer.GetComponent<MeshFilter>();

            if (filter == null)
                return;

            filter.sharedMesh = chunk.Mesh;

            RecalculateChunkBounds(chunk);
        }

        // ------------------------------------------------------------
        // SURFACE SAMPLING
        // ------------------------------------------------------------

        private bool BuildSurfaceTriangleCache(Mesh mesh)
        {
            if (mesh == null)
                return false;

            if (!mesh.isReadable)
            {
                UnityEngine.Debug.LogError(
                    "[SpriteCrowdGenerator] Source mesh '" +
                    mesh.name +
                    "' is not CPU-readable (Read/Write is disabled in the model importer). " +
                    "Enable Read/Write on the source asset.",
                    this
                );

                return false;
            }

            Vector3[] vertices = mesh.vertices;
            List<SurfaceTriangle> triangles = new List<SurfaceTriangle>();

            _totalSurfaceArea = 0f;

            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                if (mesh.GetTopology(subMesh) != MeshTopology.Triangles)
                    continue;

                int[] indices = mesh.GetIndices(subMesh);

                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    int ia = indices[i];
                    int ib = indices[i + 1];
                    int ic = indices[i + 2];

                    if (ia < 0 || ib < 0 || ic < 0 ||
                        ia >= vertices.Length ||
                        ib >= vertices.Length ||
                        ic >= vertices.Length)
                        continue;

                    Vector3 a = vertices[ia];
                    Vector3 b = vertices[ib];
                    Vector3 c = vertices[ic];

                    Vector3 worldA = transform.TransformPoint(a);
                    Vector3 worldB = transform.TransformPoint(b);
                    Vector3 worldC = transform.TransformPoint(c);

                    Vector3 cross = Vector3.Cross(
                        worldB - worldA,
                        worldC - worldA
                    );

                    float area = cross.magnitude * 0.5f;

                    if (area <= 0.000001f)
                        continue;

                    _totalSurfaceArea += area;

                    triangles.Add(new SurfaceTriangle
                    {
                        A = a,
                        B = b,
                        C = c,
                        Normal = Vector3.Cross(b - a, c - a).normalized,
                        CumulativeArea = _totalSurfaceArea
                    });
                }
            }

            _surfaceTriangles = triangles.ToArray();

            return _surfaceTriangles.Length > 0 && _totalSurfaceArea > 0f;
        }

        private void SampleSurface(
            System.Random random,
            Matrix4x4 normalMatrix,
            out Vector3 localPosition,
            out Vector3 worldNormal)
        {
            float sample = (float)random.NextDouble() * _totalSurfaceArea;

            int low = 0;
            int high = _surfaceTriangles.Length - 1;

            while (low < high)
            {
                int middle = (low + high) >> 1;

                if (sample <= _surfaceTriangles[middle].CumulativeArea)
                    high = middle;
                else
                    low = middle + 1;
            }

            SurfaceTriangle triangle = _surfaceTriangles[low];

            float root = Mathf.Sqrt((float)random.NextDouble());
            float v = (float)random.NextDouble();

            float wa = 1f - root;
            float wb = root * (1f - v);
            float wc = root * v;

            localPosition =
                triangle.A * wa +
                triangle.B * wb +
                triangle.C * wc;

            worldNormal = normalMatrix.MultiplyVector(triangle.Normal).normalized;
        }

        // ------------------------------------------------------------
        // VARIATIONS
        // ------------------------------------------------------------

        private bool HasValidVariant()
        {
            if (_sprites == null)
                return false;

            for (int i = 0; i < _sprites.Count; i++)
            {
                SpriteVariant entry = _sprites[i];

                if (IsValidVariant(entry) && entry.Weight > 0f)
                    return true;
            }

            return false;
        }

        private int PickSpriteIndex(System.Random random)
        {
            if (_sprites == null)
                return -1;

            float total = 0f;

            for (int i = 0; i < _sprites.Count; i++)
            {
                SpriteVariant entry = _sprites[i];

                if (IsValidVariant(entry))
                    total += Mathf.Max(0f, entry.Weight);
            }

            if (total <= 0f)
                return -1;

            float value = (float)random.NextDouble() * total;

            for (int i = 0; i < _sprites.Count; i++)
            {
                SpriteVariant entry = _sprites[i];

                if (!IsValidVariant(entry))
                    continue;

                value -= Mathf.Max(0f, entry.Weight);

                if (value <= 0f)
                    return i;
            }

            return -1;
        }

        private float PickScale(System.Random random)
        {
            if (_scales == null || _scales.Count == 0)
                return 1f;

            ScaleVariation entry = _scales[random.Next(_scales.Count)];

            if (entry == null)
                return 1f;

            float min = Mathf.Max(0.001f, Mathf.Min(entry.Min, entry.Max));
            float max = Mathf.Max(min, Mathf.Max(entry.Min, entry.Max));

            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        private Color PickColor(System.Random random)
        {
            if (_colors == null || _colors.Count == 0)
                return Color.white;

            float total = 0f;

            for (int i = 0; i < _colors.Count; i++)
            {
                if (_colors[i] != null)
                    total += Mathf.Max(0f, _colors[i].Weight);
            }

            if (total <= 0f)
                return Color.white;

            float value = (float)random.NextDouble() * total;

            for (int i = 0; i < _colors.Count; i++)
            {
                ColorVariation entry = _colors[i];

                if (entry == null)
                    continue;

                value -= Mathf.Max(0f, entry.Weight);

                if (value <= 0f)
                    return entry.Color;
            }

            return Color.white;
        }

        // ------------------------------------------------------------
        // PUBLIC API
        // ------------------------------------------------------------

        public int GetChunkCount()
        {
            return _chunks.Count;
        }

        public int GetGeneratedInstanceCount()
        {
            int total = 0;

            for (int i = 0; i < _chunks.Count; i++)
            {
                if (_chunks[i] != null)
                    total += _chunks[i].Instances.Count;
            }

            return total;
        }

        public void SetTargetCamera(Camera camera)
        {
            _targetCamera = camera;
            _cachedCamera = camera;
            _lastResolvedCamera = camera;
            _billboardAxesInitialized = false;
        }

        public void RefreshBillboard()
        {
            _billboardAxesInitialized = false;
        }

        public void RefreshCullingBounds()
        {
            RecalculateAllChunkBounds();
        }

        // ------------------------------------------------------------
        // CLEANUP
        // ------------------------------------------------------------

        [ContextMenu("Clear Generated Crowd")]
        public void ClearGenerated()
        {
            if (_isGenerating)
                return;

            ClearGeneratedInternal();

            _generatedChunkSize = -1f;
            _generatedInstanceCount = -1;
            _generatedSeed = int.MinValue;
            _billboardAxesInitialized = false;
        }

        private void ClearGeneratedInternal()
        {
            ClearGeneratedObjects();
        }

        private void ClearGeneratedImmediate()
        {
            ClearGeneratedObjects();

            _generatedChunkSize = -1f;
            _generatedInstanceCount = -1;
            _generatedSeed = int.MinValue;
            _billboardAxesInitialized = false;
        }


        private void ClearGeneratedObjects()
        {
            if (_generatedRoot == null && !string.IsNullOrEmpty(_generatedRootName))
            {
                Transform existing = transform.Find(_generatedRootName);

                if (existing != null)
                    _generatedRoot = existing;
            }

            for (int i = 0; i < _chunks.Count; i++)
            {
                CrowdChunk chunk = _chunks[i];

                if (chunk != null && chunk.Mesh != null)
                    DestroyGeneratedObject(chunk.Mesh);
            }

            _chunks.Clear();
            _chunkLookup.Clear();

            if (_generatedRoot != null)
            {
                // Destroy() is deferred during Play Mode.
                // Rename the old root so EnsureGeneratedRoot cannot find it
                // and accidentally reuse an object scheduled for destruction.
                if (Application.isPlaying)
                {
                    _generatedRoot.name =
                        _generatedRootName + "_PendingDestroy_" + GetEntityId();
                }

                DestroyGeneratedObject(_generatedRoot.gameObject);
            }

            _generatedRoot = null;
            _propertiesInitialized = false;
        }


        private static void DestroyGeneratedObject(UnityEngine.Object target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
