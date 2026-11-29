using SynthOfRage.Scripts.Utilities.Render;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Dev.Vincent._ToonShaders.CrowdSystem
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

        private static readonly int MainTexId =
            Shader.PropertyToID("_MainTex");

        private static readonly int ColorId =
            Shader.PropertyToID("_Color");

        private static readonly int BreathingEnabledId =
            Shader.PropertyToID("_BreathingEnabled");

        // ---------------------------------------------------------
        // Sprite
        // ---------------------------------------------------------

        [Header("Sprite")]

        [SerializeField]
        private Sprite sourceSprite;

        [Tooltip("Optional material override. If empty, the existing MeshRenderer material is preserved.")]
        [SerializeField]
        private Material materialOverride;

        [SerializeField]
        private Color spriteColor = Color.white;

        [Tooltip("Multiplier applied to the Sprite dimensions.")]
        [SerializeField, Min(0.001f)]
        private float spriteScale = 1f;

        // ---------------------------------------------------------
        // Billboard
        // ---------------------------------------------------------

        [Header("Billboard")]

        [SerializeField]
        private bool billboardEnabled = true;

        [SerializeField]
        private Camera targetCamera;

        [Tooltip("Uses the complete camera orientation, including roll.")]
        [SerializeField]
        private bool useCameraRoll = true;

        [Tooltip("Uses world up when camera roll is disabled.")]
        [SerializeField]
        private bool useWorldUpWhenNoCameraRoll = true;

        // ---------------------------------------------------------
        // Breathing
        // ---------------------------------------------------------

        [Header("Breathing")]

        [SerializeField]
        private bool breathingEnabled = true;

        [SerializeField, Range(0f, 0.2f)]
        private float breathingIntensity = 0.035f;

        [SerializeField, Range(0f, 10f)]
        private float breathingSpeed = 1.8f;

        [Tooltip("X = horizontal breathing, Y = vertical breathing.")]
        [SerializeField]
        private Vector2 breathingDirection = new Vector2(0.15f, 1f);

        [Tooltip("Phase offset in radians.")]
        [SerializeField]
        private float breathingPhase;

        // ---------------------------------------------------------
        // Rendering
        // ---------------------------------------------------------

        [Header("Rendering")]

        [SerializeField]
        private bool castShadows;

        [SerializeField]
        private bool receiveShadows;

        [Tooltip("Additional local-space padding around the generated mesh bounds.")]
        [SerializeField, Min(0f)]
        private float boundsPadding = 0.05f;

        // ---------------------------------------------------------
        // Outline
        // ---------------------------------------------------------

        [Header("Sprite3D Outline")]

        [SerializeField]
        private bool outlineEnabled = true;

        [SerializeField]
        private bool affectOtherOutlines = true;

        // ---------------------------------------------------------
        // Internal
        // ---------------------------------------------------------

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;

        private Mesh generatedMesh;

        private Vector3[] vertices;
        private Vector2[] uvs;

        private MaterialPropertyBlock propertyBlock;

        private Sprite3DOutlineToggle outlineToggle;

        private bool isInitialized;
        private bool isUpdating;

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
            spriteScale = Mathf.Max(0.001f, spriteScale);
            boundsPadding = Mathf.Max(0f, boundsPadding);

            if (!isActiveAndEnabled)
                return;

            InitializeComponents();
            RebuildMesh();
        }

        private void LateUpdate()
        {
            if (!isInitialized || generatedMesh == null || isUpdating)
                return;

            Camera cam = targetCamera != null
                ? targetCamera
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

            float time = Application.isPlaying
                ? Time.time
                : (float)Time.realtimeSinceStartup;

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
            if (meshFilter == null)
                meshFilter = GetComponent<MeshFilter>();

            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();

            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

            if (outlineToggle == null)
                outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (outlineToggle == null)
                outlineToggle = gameObject.AddComponent<Sprite3DOutlineToggle>();

            isInitialized = true;
        }

        // ---------------------------------------------------------
        // Mesh Generation
        // ---------------------------------------------------------

        [ContextMenu("Rebuild Sprite Mesh")]
        public void RebuildMesh()
        {
            if (isUpdating)
                return;

            InitializeComponents();

            isUpdating = true;

            try
            {
                ClearGeneratedMesh();

                if (sourceSprite == null)
                {
                    Debug.LogWarning(
                        "[Sprite3DMeshInstance] No source Sprite assigned.",
                        this
                    );

                    return;
                }

                Texture spriteTexture = sourceSprite.texture;

                if (spriteTexture == null)
                {
                    Debug.LogError(
                        "[Sprite3DMeshInstance] Source Sprite has no texture.",
                        this
                    );

                    return;
                }

                float pixelsPerUnit = Mathf.Max(
                    0.0001f,
                    sourceSprite.pixelsPerUnit
                );

                Rect spriteRect = sourceSprite.rect;

                float width =
                    spriteRect.width / pixelsPerUnit * spriteScale;

                float height =
                    spriteRect.height / pixelsPerUnit * spriteScale;

                float halfWidth = width * 0.5f;

                // -------------------------------------------------
                // UV Generation
                // -------------------------------------------------

                Rect textureRect;

                try
                {
                    textureRect = sourceSprite.textureRect;
                }
                catch (System.Exception exception)
                {
                    Debug.LogError(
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

                vertices = new Vector3[VertexCount];
                uvs = new Vector2[VertexCount];

                // Bottom-center pivot.

                vertices[0] = new Vector3(-halfWidth, 0f, 0f);
                vertices[1] = new Vector3(-halfWidth, height, 0f);
                vertices[2] = new Vector3(halfWidth, height, 0f);
                vertices[3] = new Vector3(halfWidth, 0f, 0f);

                uvs[0] = new Vector2(u0, v0);
                uvs[1] = new Vector2(u0, v1);
                uvs[2] = new Vector2(u1, v1);
                uvs[3] = new Vector2(u1, v0);

                // -------------------------------------------------
                // Triangle Generation
                // -------------------------------------------------

                int[] triangles =
                {
                    0, 1, 2,
                    0, 2, 3
                };

                generatedMesh = new Mesh
                {
                    name = sourceSprite.name + "_Sprite3DMesh",
                    hideFlags = HideFlags.DontSave
                };

                generatedMesh.MarkDynamic();

                generatedMesh.vertices = vertices;
                generatedMesh.uv = uvs;
                generatedMesh.triangles = triangles;

                generatedMesh.colors = new Color[]
                {
                    Color.white,
                    Color.white,
                    Color.white,
                    Color.white
                };

                meshFilter.sharedMesh = generatedMesh;

                // -------------------------------------------------
                // Material
                // -------------------------------------------------

                if (materialOverride != null)
                    meshRenderer.sharedMaterial = materialOverride;

                meshRenderer.shadowCastingMode = castShadows
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;

                meshRenderer.receiveShadows = receiveShadows;

                UpdateMaterialProperties(spriteTexture);

                // -------------------------------------------------
                // Outline
                // -------------------------------------------------

                UpdateOutlineSettings();

                UpdateMeshBounds();
            }
            finally
            {
                isUpdating = false;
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
            if (!billboardEnabled || cam == null)
            {
                right = transform.right;
                up = transform.up;
                return;
            }

            Transform cameraTransform = cam.transform;

            if (useCameraRoll)
            {
                right = cameraTransform.right;
                up = cameraTransform.up;
                return;
            }

            Vector3 forward = cameraTransform.forward;

            Vector3 referenceUp = useWorldUpWhenNoCameraRoll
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
            if (generatedMesh == null || vertices == null)
                return;

            float pulse = breathingEnabled
                ? Mathf.Sin(
                    time * breathingSpeed + breathingPhase
                  ) * breathingIntensity
                : 0f;

            float widthScale = Mathf.Max(
                0.01f,
                1f + pulse * breathingDirection.x
            );

            float heightScale = Mathf.Max(
                0.01f,
                1f + pulse * breathingDirection.y
            );

            float pixelsPerUnit = Mathf.Max(
                0.0001f,
                sourceSprite.pixelsPerUnit
            );

            float halfWidth =
                sourceSprite.rect.width /
                pixelsPerUnit *
                spriteScale *
                0.5f;

            float height =
                sourceSprite.rect.height /
                pixelsPerUnit *
                spriteScale;

            halfWidth *= widthScale;
            height *= heightScale;

            // Bottom-center remains fixed.

            Vector3 left = -right * halfWidth;
            Vector3 rightBase = right * halfWidth;

            vertices[0] = left;
            vertices[1] = left + up * height;
            vertices[2] = rightBase + up * height;
            vertices[3] = rightBase;

            generatedMesh.SetVertices(vertices);

            UpdateMeshBounds();
        }

        // ---------------------------------------------------------
        // Mesh Bounds
        // ---------------------------------------------------------

        private void UpdateMeshBounds()
        {
            if (generatedMesh == null || vertices == null)
                return;

            Bounds bounds = new Bounds(
                vertices[0],
                Vector3.zero
            );

            for (int i = 1; i < vertices.Length; i++)
                bounds.Encapsulate(vertices[i]);

            bounds.Expand(boundsPadding * 2f);

            generatedMesh.bounds = bounds;

            if (meshRenderer != null)
                meshRenderer.localBounds = bounds;
        }

        // ---------------------------------------------------------
        // Material Properties
        // ---------------------------------------------------------

        private void UpdateMaterialProperties(Texture spriteTexture)
        {
            if (meshRenderer == null)
                return;

            meshRenderer.GetPropertyBlock(propertyBlock);

            propertyBlock.SetTexture(
                MainTexId,
                spriteTexture
            );

            propertyBlock.SetColor(
                ColorId,
                spriteColor
            );

            // Breathing is handled by CPU mesh deformation.
            propertyBlock.SetFloat(
                BreathingEnabledId,
                0f
            );

            meshRenderer.SetPropertyBlock(propertyBlock);
        }

        // ---------------------------------------------------------
        // Outline
        // ---------------------------------------------------------

        private void UpdateOutlineSettings()
        {
            if (outlineToggle == null)
                outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (outlineToggle == null)
            {
                Debug.LogError(
                    "[Sprite3DMeshInstance] Sprite3DOutlineToggle is missing.",
                    this
                );

                return;
            }

            outlineToggle.SetAffectOtherOutlines(
                affectOtherOutlines
            );

            outlineToggle.SetOutlineEnabled(
                outlineEnabled
            );
        }

        public void SetOutlineEnabled(bool enabled)
        {
            outlineEnabled = enabled;

            if (outlineToggle == null)
                outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (outlineToggle != null)
                outlineToggle.SetOutlineEnabled(enabled);
        }

        public void EnableOutline()
        {
            SetOutlineEnabled(true);
        }

        public void DisableOutline()
        {
            SetOutlineEnabled(false);
        }

        public void SetAffectOtherOutlines(bool enabled)
        {
            affectOtherOutlines = enabled;

            if (outlineToggle == null)
                outlineToggle = GetComponent<Sprite3DOutlineToggle>();

            if (outlineToggle != null)
                outlineToggle.SetAffectOtherOutlines(enabled);
        }

        // ---------------------------------------------------------
        // Runtime Controls
        // ---------------------------------------------------------

        public void SetSprite(Sprite sprite)
        {
            sourceSprite = sprite;
            RebuildMesh();
        }

        public void SetSpriteColor(Color color)
        {
            spriteColor = color;

            if (sourceSprite != null)
                UpdateMaterialProperties(sourceSprite.texture);
        }

        public void SetBreathingEnabled(bool enabled)
        {
            breathingEnabled = enabled;
        }

        public void SetBillboardEnabled(bool enabled)
        {
            billboardEnabled = enabled;
        }

        public void SetTargetCamera(Camera camera)
        {
            targetCamera = camera;
        }

        public void SetBreathingPhase(float phase)
        {
            breathingPhase = phase;
        }

        // ---------------------------------------------------------
        // Cleanup
        // ---------------------------------------------------------

        [ContextMenu("Clear Generated Mesh")]
        public void ClearGeneratedMesh()
        {
            if (meshFilter == null)
                meshFilter = GetComponent<MeshFilter>();

            if (generatedMesh != null)
            {
                if (meshFilter != null &&
                    meshFilter.sharedMesh == generatedMesh)
                {
                    meshFilter.sharedMesh = null;
                }

                if (Application.isPlaying)
                    Destroy(generatedMesh);
                else
                    DestroyImmediate(generatedMesh);
            }

            generatedMesh = null;
            vertices = null;
            uvs = null;
        }
    }
}
