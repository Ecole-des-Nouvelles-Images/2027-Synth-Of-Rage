using SynthOfRage.Scripts.Utilities.Render;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.FX
{
    /// <summary>
    /// Generates and animates one independent Sprite3D quad.
    /// Supports camera-facing billboarding and vertex-based breathing.
    /// The sprite pivot is always bottom-center.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(
        typeof(MeshFilter),
        typeof(MeshRenderer),
        typeof(Sprite3DOutlineToggle)
    )]
    public sealed class Sprite3DMeshInstance : MonoBehaviour
    {
        // ---------------------------------------------------------
        // Shader Properties
        // ---------------------------------------------------------

        private static readonly int _mainTexId =
            Shader.PropertyToID("_MainTex");

        private static readonly int _colorId =
            Shader.PropertyToID("_Color");

        private static readonly int _breathingEnabledId =
            Shader.PropertyToID("_BreathingEnabled");

        // ---------------------------------------------------------
        // Sprite
        // ---------------------------------------------------------

        [FormerlySerializedAs("sourceSprite")]
        [Header("Sprite")]

        [SerializeField]
        private Sprite _sourceSprite;

        [FormerlySerializedAs("materialOverride")]
        [Tooltip("Optional material override. If empty, the existing MeshRenderer material is preserved.")]
        [SerializeField]
        private Material _materialOverride;

        [FormerlySerializedAs("spriteColor")] [SerializeField]
        private Color _spriteColor = Color.white;

        [FormerlySerializedAs("spriteScale")]
        [Tooltip("Multiplier applied to the Sprite dimensions.")]
        [SerializeField, Min(0.001f)]
        private float _spriteScale = 1f;

        // ---------------------------------------------------------
        // Billboard
        // ---------------------------------------------------------

        [FormerlySerializedAs("billboardEnabled")]
        [Header("Billboard")]

        [SerializeField]
        private bool _billboardEnabled = true;

        [FormerlySerializedAs("targetCamera")] [SerializeField]
        private Camera _targetCamera;

        [FormerlySerializedAs("useCameraRoll")]
        [Tooltip("Uses the complete camera orientation, including roll.")]
        [SerializeField]
        private bool _useCameraRoll = true;

        [FormerlySerializedAs("useWorldUpWhenNoCameraRoll")]
        [Tooltip("Uses world up when camera roll is disabled.")]
        [SerializeField]
        private bool _useWorldUpWhenNoCameraRoll = true;

        // ---------------------------------------------------------
        // Breathing
        // ---------------------------------------------------------

        [FormerlySerializedAs("breathingEnabled")]
        [Header("Breathing")]

        [SerializeField]
        private bool _breathingEnabled = true;

        [FormerlySerializedAs("breathingIntensity")] [SerializeField, Range(0f, 0.2f)]
        private float _breathingIntensity = 0.035f;

        [FormerlySerializedAs("breathingSpeed")] [SerializeField, Range(0f, 10f)]
        private float _breathingSpeed = 1.8f;

        [FormerlySerializedAs("breathingDirection")]
        [Tooltip("X = horizontal breathing, Y = vertical breathing.")]
        [SerializeField]
        private Vector2 _breathingDirection = new Vector2(0.15f, 1f);

        [FormerlySerializedAs("breathingPhase")]
        [Tooltip("Phase offset in radians.")]
        [SerializeField]
        private float _breathingPhase;

        // ---------------------------------------------------------
        // Rendering
        // ---------------------------------------------------------

        [FormerlySerializedAs("castShadows")]
        [Header("Rendering")]

        [SerializeField]
        private bool _castShadows;

        [FormerlySerializedAs("receiveShadows")] [SerializeField]
        private bool _receiveShadows;

        [FormerlySerializedAs("boundsPadding")]
        [Tooltip("Additional local-space padding around the generated mesh bounds.")]
        [SerializeField, Min(0f)]
        private float _boundsPadding = 0.05f;

        // ---------------------------------------------------------
        // Outline
        // ---------------------------------------------------------

        [FormerlySerializedAs("outlineEnabled")]
        [Header("Sprite3D Outline")]

        [SerializeField]
        private bool _outlineEnabled = true;

        [FormerlySerializedAs("affectOtherOutlines")] [SerializeField]
        private bool _affectOtherOutlines = true;

        // ---------------------------------------------------------
        // Internal
        // ---------------------------------------------------------

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;

        private Mesh _generatedMesh;

        private Vector3[] _vertices;
        private Vector2[] _uvs;

        private MaterialPropertyBlock _propertyBlock;

        private Sprite3DOutlineToggle _outlineToggle;

        private bool _isInitialized;
        private bool _isUpdating;

        private const int VertexCount = 4;

        // ---------------------------------------------------------
        // Unity Lifecycle
        // ---------------------------------------------------------

        private void OnEnable()
        {
            InitializeComponents();
            RebuildMesh();
        }

        private void OnDisable()
        {
            ClearGeneratedMesh();
        }

        private void OnDestroy()
        {
            ClearGeneratedMesh();
        }

        private void OnValidate()
        {
            _spriteScale = Mathf.Max(0.001f, _spriteScale);
            _boundsPadding = Mathf.Max(0f, _boundsPadding);

            if (!isActiveAndEnabled)
                return;

            InitializeComponents();
            RebuildMesh();
        }

        private void LateUpdate()
        {
            if (!_isInitialized || _generatedMesh == null || _isUpdating)
                return;

            Camera cam = _targetCamera != null
                ? _targetCamera
                : Camera.main;

            Vector3 rightWorld;
            Vector3 upWorld;

            GetBillboardAxes(
                cam,
                out rightWorld,
                out upWorld
            );

            Vector3 rightLocal =
                transform.InverseTransformVector(rightWorld);

            Vector3 upLocal =
                transform.InverseTransformVector(upWorld);

            float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

            UpdateMeshVertices(
                rightLocal,
                upLocal,
                time
            );
        }

        // ---------------------------------------------------------
        // Initialization
        // ---------------------------------------------------------

        private void InitializeComponents()
        {
            if (_meshFilter == null)
                _meshFilter = GetComponent<MeshFilter>();

            if (_meshRenderer == null)
                _meshRenderer = GetComponent<MeshRenderer>();

            if (_propertyBlock == null)
                _propertyBlock = new MaterialPropertyBlock();

            if (_outlineToggle == null)
                _outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (_outlineToggle == null)
                _outlineToggle = gameObject.AddComponent<Sprite3DOutlineToggle>();

            _isInitialized = true;
        }

        // ---------------------------------------------------------
        // Mesh Generation
        // ---------------------------------------------------------

        [ContextMenu("Rebuild Sprite Mesh")]
        public void RebuildMesh()
        {
            if (_isUpdating)
                return;

            InitializeComponents();

            _isUpdating = true;

            try
            {
                ClearGeneratedMesh();

                if (_sourceSprite == null)
                {
                    UnityEngine.Debug.LogWarning(
                        "[Sprite3DMeshInstance] No source Sprite assigned.",
                        this
                    );

                    return;
                }

                Texture spriteTexture = _sourceSprite.texture;

                if (spriteTexture == null)
                {
                    UnityEngine.Debug.LogError(
                        "[Sprite3DMeshInstance] Source Sprite has no texture.",
                        this
                    );

                    return;
                }

                float pixelsPerUnit = Mathf.Max(
                    0.0001f,
                    _sourceSprite.pixelsPerUnit
                );

                Rect spriteRect = _sourceSprite.rect;

                float width =
                    spriteRect.width / pixelsPerUnit * _spriteScale;

                float height =
                    spriteRect.height / pixelsPerUnit * _spriteScale;

                float halfWidth = width * 0.5f;

                // -------------------------------------------------
                // UV Generation
                // -------------------------------------------------

                Rect textureRect;

                try
                {
                    textureRect = _sourceSprite.textureRect;
                }
                catch (System.Exception exception)
                {
                    UnityEngine.Debug.LogError(
                        "[Sprite3DMeshInstance] Unable to access Sprite textureRect. " +
                        "Check whether the Sprite uses tight packing.\n" +
                        exception.Message,
                        this
                    );

                    return;
                }

                float u0 = textureRect.xMin / spriteTexture.width;
                float u1 = textureRect.xMax / spriteTexture.width;

                float v0 = textureRect.yMin / spriteTexture.height;
                float v1 = textureRect.yMax / spriteTexture.height;

                // -------------------------------------------------
                // Vertex Generation
                // -------------------------------------------------

                _vertices = new Vector3[VertexCount];
                _uvs = new Vector2[VertexCount];

                // Bottom-center pivot.

                _vertices[0] = new Vector3(-halfWidth, 0f, 0f);
                _vertices[1] = new Vector3(-halfWidth, height, 0f);
                _vertices[2] = new Vector3(halfWidth, height, 0f);
                _vertices[3] = new Vector3(halfWidth, 0f, 0f);

                _uvs[0] = new Vector2(u0, v0);
                _uvs[1] = new Vector2(u0, v1);
                _uvs[2] = new Vector2(u1, v1);
                _uvs[3] = new Vector2(u1, v0);

                // -------------------------------------------------
                // Triangle Generation
                // -------------------------------------------------

                int[] triangles =
                {
                    0, 1, 2,
                    0, 2, 3
                };

                _generatedMesh = new Mesh
                {
                    name = _sourceSprite.name + "_Sprite3DMesh",
                    hideFlags = HideFlags.DontSave
                };

                _generatedMesh.MarkDynamic();

                _generatedMesh.vertices = _vertices;
                _generatedMesh.uv = _uvs;
                _generatedMesh.triangles = triangles;

                _generatedMesh.colors = new[]
                {
                    Color.white,
                    Color.white,
                    Color.white,
                    Color.white
                };

                _meshFilter.sharedMesh = _generatedMesh;

                // -------------------------------------------------
                // Material
                // -------------------------------------------------

                if (_materialOverride != null)
                    _meshRenderer.sharedMaterial = _materialOverride;

                _meshRenderer.shadowCastingMode = _castShadows
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;

                _meshRenderer.receiveShadows = _receiveShadows;

                UpdateMaterialProperties(spriteTexture);

                // -------------------------------------------------
                // Outline
                // -------------------------------------------------

                UpdateOutlineSettings();

                UpdateMeshBounds();
            }
            finally
            {
                _isUpdating = false;
            }
        }

        // ---------------------------------------------------------
        // Billboard
        // ---------------------------------------------------------

        private void GetBillboardAxes(
            Camera cam,
            out Vector3 right,
            out Vector3 up)
        {
            if (!_billboardEnabled || cam == null)
            {
                right = transform.right;
                up = transform.up;
                return;
            }

            Transform cameraTransform = cam.transform;

            if (_useCameraRoll)
            {
                right = cameraTransform.right;
                up = cameraTransform.up;
                return;
            }

            Vector3 forward = cameraTransform.forward;

            Vector3 referenceUp = _useWorldUpWhenNoCameraRoll
                ? Vector3.up
                : transform.up;

            right = Vector3.Cross(referenceUp, forward);

            if (right.sqrMagnitude < 0.000001f)
                right = cameraTransform.right;
            else
                right.Normalize();

            up = Vector3.Cross(forward, right).normalized;
        }

        // ---------------------------------------------------------
        // Breathing / Vertex Update
        // ---------------------------------------------------------

        private void UpdateMeshVertices(
            Vector3 right,
            Vector3 up,
            float time)
        {
            if (_generatedMesh == null || _vertices == null)
                return;

            float pulse = _breathingEnabled
                ? Mathf.Sin(
                    time * _breathingSpeed + _breathingPhase
                  ) * _breathingIntensity
                : 0f;

            float widthScale = Mathf.Max(
                0.01f,
                1f + pulse * _breathingDirection.x
            );

            float heightScale = Mathf.Max(
                0.01f,
                1f + pulse * _breathingDirection.y
            );

            float pixelsPerUnit = Mathf.Max(
                0.0001f,
                _sourceSprite.pixelsPerUnit
            );

            float halfWidth =
                _sourceSprite.rect.width /
                pixelsPerUnit *
                _spriteScale *
                0.5f;

            float height =
                _sourceSprite.rect.height /
                pixelsPerUnit *
                _spriteScale;

            halfWidth *= widthScale;
            height *= heightScale;

            // Bottom-center remains fixed.

            Vector3 left = -right * halfWidth;
            Vector3 rightBase = right * halfWidth;

            _vertices[0] = left;
            _vertices[1] = left + up * height;
            _vertices[2] = rightBase + up * height;
            _vertices[3] = rightBase;

            _generatedMesh.SetVertices(_vertices);

            UpdateMeshBounds();
        }

        // ---------------------------------------------------------
        // Mesh Bounds
        // ---------------------------------------------------------

        private void UpdateMeshBounds()
        {
            if (_generatedMesh == null || _vertices == null)
                return;

            Bounds bounds = new Bounds(
                _vertices[0],
                Vector3.zero
            );

            for (int i = 1; i < _vertices.Length; i++)
                bounds.Encapsulate(_vertices[i]);

            bounds.Expand(_boundsPadding * 2f);

            _generatedMesh.bounds = bounds;

            if (_meshRenderer != null)
                _meshRenderer.localBounds = bounds;
        }

        // ---------------------------------------------------------
        // Material Properties
        // ---------------------------------------------------------

        private void UpdateMaterialProperties(Texture spriteTexture)
        {
            if (_meshRenderer == null)
                return;

            _meshRenderer.GetPropertyBlock(_propertyBlock);

            _propertyBlock.SetTexture(
                _mainTexId,
                spriteTexture
            );

            _propertyBlock.SetColor(
                _colorId,
                _spriteColor
            );

            // Breathing is handled by CPU mesh deformation.
            _propertyBlock.SetFloat(
                _breathingEnabledId,
                0f
            );

            _meshRenderer.SetPropertyBlock(_propertyBlock);
        }

        // ---------------------------------------------------------
        // Outline
        // ---------------------------------------------------------

        private void UpdateOutlineSettings()
        {
            if (_outlineToggle == null)
                _outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (_outlineToggle == null)
            {
                UnityEngine.Debug.LogError(
                    "[Sprite3DMeshInstance] Sprite3DOutlineToggle is missing.",
                    this
                );

                return;
            }

            _outlineToggle.SetAffectOtherOutlines(
                _affectOtherOutlines
            );

            _outlineToggle.SetOutlineEnabled(
                _outlineEnabled
            );
        }

        public void SetOutlineEnabled(bool on)
        {
            _outlineEnabled = on;

            if (_outlineToggle == null)
                _outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (_outlineToggle != null)
                _outlineToggle.SetOutlineEnabled(on);
        }

        public void EnableOutline()
        {
            SetOutlineEnabled(true);
        }

        public void DisableOutline()
        {
            SetOutlineEnabled(false);
        }

        public void SetAffectOtherOutlines(bool on)
        {
            _affectOtherOutlines = on;

            if (_outlineToggle == null)
                _outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (_outlineToggle != null)
                _outlineToggle.SetAffectOtherOutlines(on);
        }

        // ---------------------------------------------------------
        // Runtime Controls
        // ---------------------------------------------------------

        public void SetSprite(Sprite sprite)
        {
            _sourceSprite = sprite;
            RebuildMesh();
        }

        public void SetSpriteColor(Color color)
        {
            _spriteColor = color;

            if (_sourceSprite != null)
                UpdateMaterialProperties(_sourceSprite.texture);
        }

        public void SetBreathingEnabled(bool on)
        {
            _breathingEnabled = on;
        }

        public void SetBillboardEnabled(bool on)
        {
            _billboardEnabled = on;
        }

        public void SetTargetCamera(Camera camera)
        {
            _targetCamera = camera;
        }

        public void SetBreathingPhase(float phase)
        {
            _breathingPhase = phase;
        }

        // ---------------------------------------------------------
        // Cleanup
        // ---------------------------------------------------------

        [ContextMenu("Clear Generated Mesh")]
        public void ClearGeneratedMesh()
        {
            if (_meshFilter == null)
                _meshFilter = GetComponent<MeshFilter>();

            if (_generatedMesh != null)
            {
                if (_meshFilter != null &&
                    _meshFilter.sharedMesh == _generatedMesh)
                {
                    _meshFilter.sharedMesh = null;
                }

                if (Application.isPlaying)
                    Destroy(_generatedMesh);
                else
                    DestroyImmediate(_generatedMesh);
            }

            _generatedMesh = null;
            _vertices = null;
            _uvs = null;
        }
    }
}
