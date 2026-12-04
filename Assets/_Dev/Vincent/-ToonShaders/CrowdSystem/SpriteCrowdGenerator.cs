
using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Utilities.Render;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace _Dev.Vincent._ToonShaders.CrowdSystem
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class SpriteCrowdGenerator : MonoBehaviour
    {
        [Serializable]
        public class SpriteVariant
        {
            public string name = "Sprite";
            public Sprite sprite;
            [Tooltip("Material using Custom/SOR/Sprite3D.")]
            public Material material;
            [Min(0f)] public float weight = 1f;
        }

        [Serializable]
        public class ScaleVariation
        {
            public string name = "Default";
            [Min(0.001f)] public float min = 1f;
            [Min(0.001f)] public float max = 1f;
        }

        [Serializable]
        public class ColorVariation
        {
            public string name = "White";
            public Color color = Color.white;
            [Min(0f)] public float weight = 1f;
        }

        private struct SurfaceTriangle
        {
            public Vector3 a;
            public Vector3 b;
            public Vector3 c;
            public Vector3 normal;
            public float cumulativeArea;
        }

        private struct SpriteInstance
        {
            public Vector3 basePosition;
            public Vector2 halfSize;
            public Color tint;
            public float phase;
        }

        private struct ChunkKey : IEquatable<ChunkKey>
        {
            public int variant;
            public Vector3Int cell;

            public bool Equals(ChunkKey other)
            {
                return variant == other.variant && cell.Equals(other.cell);
            }

            public override bool Equals(object obj)
            {
                return obj is ChunkKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = variant;
                    hash = (hash * 397) ^ cell.x;
                    hash = (hash * 397) ^ cell.y;
                    hash = (hash * 397) ^ cell.z;
                    return hash;
                }
            }
        }

        private sealed class CrowdChunk
        {
            public int variantIndex;
            public Vector3Int cell;

            public List<SpriteInstance> instances = new List<SpriteInstance>(64);

            public Mesh mesh;
            public MeshRenderer renderer;

            public Vector3[] vertices;

            // Actual geometry bounds, used for frustum culling.
            public Bounds localBounds;

            // The theoretical spatial cell, used for debug visualization.
            public Bounds cellBounds;

            public bool wasVisible;
        }

        [Header("Distribution")]
        [SerializeField, Min(0)] private int instanceCount = 1000;
        [SerializeField] private int seed = 12345;
        [SerializeField, Min(0.25f)] private float chunkSize = 8f;
        [SerializeField, Min(0f)] private float surfaceOffset = 0.005f;
        [SerializeField] private bool regenerateOnEnable = true;

        [Header("Sprite Library")]
        [SerializeField] private List<SpriteVariant> sprites = new List<SpriteVariant>();

        [Header("Scale Variations")]
        [SerializeField] private List<ScaleVariation> scales = new List<ScaleVariation>
        {
            new ScaleVariation { name = "Small", min = 0.75f, max = 0.9f },
            new ScaleVariation { name = "Medium", min = 0.9f, max = 1.1f },
            new ScaleVariation { name = "Large", min = 1.1f, max = 1.3f }
        };

        [Header("Color Variations")]
        [SerializeField] private List<ColorVariation> colors = new List<ColorVariation>
        {
            new ColorVariation { name = "Natural", color = Color.white, weight = 1f },
            new ColorVariation { name = "Light", color = new Color(0.9f, 1f, 0.88f, 1f), weight = 1f },
            new ColorVariation { name = "Warm", color = new Color(1f, 0.9f, 0.75f, 1f), weight = 1f }
        };

        [Header("Breathing")]
        [SerializeField] private bool breathingEnabled = true;
        [SerializeField, Range(0f, 0.2f)] private float breathingIntensity = 0.035f;
        [SerializeField, Range(0f, 10f)] private float breathingSpeed = 1.8f;
        [SerializeField] private Vector3 breathingDirection = new Vector3(0f, 1f, 0f);
        [SerializeField] private bool randomizeBreathingPhase = true;

        [Header("Billboard")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private bool billboard = true;
        [SerializeField] private bool useCameraRoll = true;
        [SerializeField] private bool useWorldUpWhenNoCameraRoll = true;

        [Header("Culling")]
        [SerializeField] private bool frustumCulling = true;
        [SerializeField, Min(0f)] private float maxVisibleDistance = 0f;
        [Tooltip("Additional local-space padding around each chunk's geometry bounds.")]
        [SerializeField, Min(0f)] private float cullingBoundsPadding = 0.25f;

        [Header("Sprite3D Outline")]
        [SerializeField] private bool crowdOutlineEnabled = true;
        [SerializeField] private bool crowdAffectOtherOutlines = true;

        [Header("Debug - Chunk Gizmos")]
        [SerializeField] private bool drawChunkBounds = true;
        [SerializeField] private bool drawChunkBoundsOnlyWhenSelected = true;

        [Tooltip("Draw theoretical spatial cell boundaries.")]
        [SerializeField] private bool drawCellBounds = true;

        [Tooltip("Draw actual geometry bounds used for culling.")]
        [SerializeField] private bool drawGeometryBounds = false;

        [SerializeField] private Color visibleChunkColor = new Color(0.1f, 1f, 0.2f, 0.9f);
        [SerializeField] private Color hiddenChunkColor = new Color(1f, 0.35f, 0.1f, 0.9f);
        [SerializeField] private Color geometryBoundsColor = new Color(0.2f, 0.7f, 1f, 0.8f);
        [SerializeField] private Color chunkCenterColor = Color.white;

        [Header("Generated Objects")]
        [SerializeField] private string generatedRootName = "__GeneratedSpriteCrowd";

        private readonly List<CrowdChunk> chunks = new List<CrowdChunk>(32);

        private readonly Dictionary<ChunkKey, CrowdChunk> chunkLookup =
            new Dictionary<ChunkKey, CrowdChunk>(32);

        private readonly Plane[] frustumPlanes = new Plane[6];

        private Transform generatedRoot;

        private SurfaceTriangle[] surfaceTriangles;
        private float totalSurfaceArea;

        private bool isGenerating;

        // Last generated configuration.
        private float generatedChunkSize = -1f;

        private int generatedInstanceCount = -1;
        private int generatedSeed = int.MinValue;

#if UNITY_EDITOR
        private bool regenerationScheduled;

        private void OnEnableEditorCleanup()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        private void OnDisableEditorCleanup()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.delayCall -= DelayedRegenerate;
            regenerationScheduled = false;
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                ClearGeneratedImmediate();
        }

        private void DelayedRegenerate()
        {
            regenerationScheduled = false;

            if (this == null || !isActiveAndEnabled || Application.isPlaying)
                return;

            if (generatedRoot == null && transform.Find(generatedRootName) == null)
                return;

            Regenerate();
        }
#endif

        private static readonly int MainTexId =
            Shader.PropertyToID("_MainTex");

        private static readonly int ColorId =
            Shader.PropertyToID("_Color");

        private static readonly int BreathingEnabledId =
            Shader.PropertyToID("_BreathingEnabled");

        private static readonly int BreathingIntensityId =
            Shader.PropertyToID("_BreathingIntensity");

        private static readonly int BreathingSpeedId =
            Shader.PropertyToID("_BreathingSpeed");

        private static readonly int BreathingDirectionId =
            Shader.PropertyToID("_BreathingDirection");

        private void OnEnable()
        {
#if UNITY_EDITOR
            OnEnableEditorCleanup();
#endif
            if (regenerateOnEnable)
                Regenerate();
        }

        private void OnValidate()
        {
            chunkSize = Mathf.Max(0.25f, chunkSize);
            cullingBoundsPadding = Mathf.Max(0f, cullingBoundsPadding);
            instanceCount = Mathf.Max(0, instanceCount);

#if UNITY_EDITOR
            // Only schedule a rebuild when a generation parameter changes.
            // This prevents unrelated Inspector changes from rebuilding meshes.
            if (!Application.isPlaying &&
                !isGenerating &&
                (generatedRoot != null || transform.Find(generatedRootName) != null) &&
                (
                    !Mathf.Approximately(chunkSize, generatedChunkSize) ||
                    instanceCount != generatedInstanceCount ||
                    seed != generatedSeed
                ))
            {
                if (!regenerationScheduled)
                {
                    regenerationScheduled = true;
                    EditorApplication.delayCall += DelayedRegenerate;
                }
            }
#endif

            UpdateAllChunkProperties();
        }

        private void UpdateAllChunkProperties()
        {
            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null || chunk.renderer == null)
                    continue;

                MaterialPropertyBlock block = new MaterialPropertyBlock();

                chunk.renderer.GetPropertyBlock(block);

                block.SetFloat(BreathingEnabledId, breathingEnabled ? 1f : 0f);
                block.SetFloat(BreathingIntensityId, breathingIntensity);
                block.SetFloat(BreathingSpeedId, breathingSpeed);

                block.SetVector(
                    BreathingDirectionId,
                    new Vector4(
                        breathingDirection.x,
                        breathingDirection.y,
                        breathingDirection.z,
                        0f
                    )
                );

                chunk.renderer.SetPropertyBlock(block);
            }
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

        private void LateUpdate()
        {
            if (isGenerating || chunks.Count == 0)
                return;

            Camera cam = targetCamera != null ? targetCamera : Camera.main;

            Vector3 cameraPosition =
                cam != null ? cam.transform.position : transform.position;

            bool runtimeCulling = Application.isPlaying;

            bool canFrustumCull =
                runtimeCulling && frustumCulling && cam != null;

            if (canFrustumCull)
                GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);

            Vector3 rightWorld;
            Vector3 upWorld;

            GetBillboardAxes(cam, out rightWorld, out upWorld);

            Vector3 rightLocal = transform.InverseTransformVector(rightWorld);
            Vector3 upLocal = transform.InverseTransformVector(upWorld);

            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null || chunk.renderer == null || chunk.mesh == null)
                    continue;

                Bounds worldBounds = TransformBounds(
                    transform.localToWorldMatrix,
                    chunk.localBounds
                );

                bool visible = true;

                if (canFrustumCull)
                {
                    visible = GeometryUtility.TestPlanesAABB(
                        frustumPlanes,
                        worldBounds
                    );
                }

                if (runtimeCulling && visible && maxVisibleDistance > 0f)
                {
                    float distanceSqr = (
                        worldBounds.ClosestPoint(cameraPosition) - cameraPosition
                    ).sqrMagnitude;

                    visible = distanceSqr <= maxVisibleDistance * maxVisibleDistance;
                }

                bool shouldEnableRenderer = !runtimeCulling || visible;

                if (chunk.renderer.enabled != shouldEnableRenderer)
                    chunk.renderer.enabled = shouldEnableRenderer;

                if (!visible)
                {
                    chunk.wasVisible = false;
                    continue;
                }

                UpdateChunkVertices(chunk, rightLocal, upLocal);

                chunk.wasVisible = true;
            }
        }

        private void OnDrawGizmos()
        {
            if (!drawChunkBounds || drawChunkBoundsOnlyWhenSelected)
                return;

            DrawChunkGizmos();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawChunkBounds || !drawChunkBoundsOnlyWhenSelected)
                return;

            DrawChunkGizmos();
        }

        private void DrawChunkGizmos()
        {
            if (chunks == null || chunks.Count == 0)
                return;

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;

            // Draw directly in generator local space.
            // This also correctly handles rotated and scaled generators.
            Gizmos.matrix = transform.localToWorldMatrix;

            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null)
                    continue;

                bool visible = !Application.isPlaying || chunk.wasVisible;

                if (drawCellBounds)
                {
                    Gizmos.color = visible
                        ? visibleChunkColor
                        : hiddenChunkColor;

                    Gizmos.DrawWireCube(
                        chunk.cellBounds.center,
                        chunk.cellBounds.size
                    );
                }

                if (drawGeometryBounds)
                {
                    Gizmos.color = geometryBoundsColor;

                    Gizmos.DrawWireCube(
                        chunk.localBounds.center,
                        chunk.localBounds.size
                    );
                }

                Gizmos.color = chunkCenterColor;

                Gizmos.DrawSphere(
                    chunk.cellBounds.center,
                    0.06f
                );
            }

            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }

        public void SetCrowdOutlineEnabled(bool enabled)
        {
            crowdOutlineEnabled = enabled;

            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null || chunk.renderer == null)
                    continue;

                Sprite3DOutlineToggle toggle =
                    chunk.renderer.GetComponent<Sprite3DOutlineToggle>();

                if (toggle != null)
                    toggle.SetOutlineEnabled(enabled);
            }
        }

        public void EnableCrowdOutline() => SetCrowdOutlineEnabled(true);

        public void DisableCrowdOutline() => SetCrowdOutlineEnabled(false);

        public void SetCrowdAffectOtherOutlines(bool enabled)
        {
            crowdAffectOtherOutlines = enabled;

            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null || chunk.renderer == null)
                    continue;

                Sprite3DOutlineToggle toggle =
                    chunk.renderer.GetComponent<Sprite3DOutlineToggle>();

                if (toggle != null)
                    toggle.SetAffectOtherOutlines(enabled);
            }
        }

        private void GetBillboardAxes(
            Camera cam,
            out Vector3 right,
            out Vector3 up)
        {
            if (!billboard || cam == null)
            {
                right = transform.right;
                up = transform.up;
                return;
            }

            if (useCameraRoll)
            {
                right = cam.transform.right;
                up = cam.transform.up;
                return;
            }

            Vector3 forward = cam.transform.forward;

            Vector3 referenceUp =
                useWorldUpWhenNoCameraRoll ? Vector3.up : transform.up;

            right = Vector3.Cross(referenceUp, forward);

            if (right.sqrMagnitude < 0.000001f)
                right = cam.transform.right;
            else
                right.Normalize();

            up = Vector3.Cross(forward, right).normalized;
        }

        private void UpdateChunkVertices(
            CrowdChunk chunk,
            Vector3 right,
            Vector3 up)
        {
            int vertex = 0;

            for (int i = 0; i < chunk.instances.Count; i++)
            {
                SpriteInstance instance = chunk.instances[i];

                float halfWidth = instance.halfSize.x;
                float height = instance.halfSize.y;

                Vector3 left =
                    instance.basePosition - right * halfWidth;

                Vector3 rightBase =
                    instance.basePosition + right * halfWidth;

                chunk.vertices[vertex++] = left;
                chunk.vertices[vertex++] = left + up * height;
                chunk.vertices[vertex++] = rightBase + up * height;
                chunk.vertices[vertex++] = rightBase;
            }

            chunk.mesh.SetVertices(chunk.vertices);
        }

        [ContextMenu("Regenerate Crowd")]
        public void Regenerate()
        {
            if (isGenerating)
                return;

            isGenerating = true;

            try
            {
                ClearGeneratedInternal();

                Mesh surface = GetComponent<MeshFilter>().sharedMesh;

                if (surface == null || instanceCount <= 0 || !HasValidVariant())
                    return;

                if (!BuildSurfaceTriangleCache(surface))
                {
                    Debug.LogWarning(
                        "[SpriteCrowdGenerator] The source mesh contains no valid triangle surface.",
                        this
                    );

                    return;
                }

                generatedRoot = new GameObject(generatedRootName).transform;

                generatedRoot.gameObject.hideFlags = HideFlags.DontSaveInEditor;

                generatedRoot.SetParent(transform, false);
                generatedRoot.localPosition = Vector3.zero;
                generatedRoot.localRotation = Quaternion.identity;
                generatedRoot.localScale = Vector3.one;

                generatedRoot.gameObject.layer = gameObject.layer;

                System.Random random = new System.Random(seed);

                float safeChunkSize = Mathf.Max(0.25f, chunkSize);

                for (int i = 0; i < instanceCount; i++)
                {
                    Vector3 localPosition;
                    Vector3 worldNormal;

                    SampleSurface(
                        random,
                        out localPosition,
                        out worldNormal
                    );

                    int variantIndex = PickSpriteIndex(random);

                    if (variantIndex < 0)
                        continue;

                    SpriteVariant variant = sprites[variantIndex];

                    float scale = PickScale(random);

                    float pixelsPerUnit =
                        Mathf.Max(0.0001f, variant.sprite.pixelsPerUnit);

                    float width =
                        variant.sprite.rect.width / pixelsPerUnit * scale;

                    float height =
                        variant.sprite.rect.height / pixelsPerUnit * scale;

                    Vector3 worldPosition =
                        transform.TransformPoint(localPosition);

                    worldPosition += worldNormal * surfaceOffset;

                    localPosition =
                        transform.InverseTransformPoint(worldPosition);

                    // Spatial partitioning in generator-local coordinates.
                    // Each cell has exactly chunkSize units per local axis.
                    Vector3Int cell = new Vector3Int(
                        Mathf.FloorToInt(localPosition.x / safeChunkSize),
                        Mathf.FloorToInt(localPosition.y / safeChunkSize),
                        Mathf.FloorToInt(localPosition.z / safeChunkSize)
                    );

                    ChunkKey key = new ChunkKey
                    {
                        variant = variantIndex,
                        cell = cell
                    };

                    if (!chunkLookup.TryGetValue(key, out CrowdChunk chunk))
                    {
                        chunk = CreateChunk(variantIndex, cell, safeChunkSize);

                        chunkLookup.Add(key, chunk);
                        chunks.Add(chunk);
                    }

                    chunk.instances.Add(new SpriteInstance
                    {
                        basePosition = localPosition,
                        halfSize = new Vector2(width * 0.5f, height),
                        tint = PickColor(random),

                        phase = randomizeBreathingPhase
                            ? (float)random.NextDouble() * Mathf.PI * 2f
                            : 0f
                    });
                }

                for (int i = 0; i < chunks.Count; i++)
                    BuildChunkMesh(chunks[i]);

                generatedChunkSize = chunkSize;
                generatedInstanceCount = instanceCount;
                generatedSeed = seed;

                Debug.Log(
                    "[SpriteCrowdGenerator] Generation complete.\n" +
                    "Instances: " + GetGeneratedInstanceCount() + "\n" +
                    "Chunks: " + chunks.Count + "\n" +
                    "Chunk Size: " + safeChunkSize + "\n" +
                    "Average instances/chunk: " +
                    (chunks.Count > 0
                        ? (GetGeneratedInstanceCount() / (float)chunks.Count).ToString("F1")
                        : "0"),
                    this
                );
            }
            finally
            {
                surfaceTriangles = null;
                totalSurfaceArea = 0f;
                isGenerating = false;
            }
        }

        private CrowdChunk CreateChunk(
            int variantIndex,
            Vector3Int cell,
            float cellSize)
        {
            SpriteVariant variant = sprites[variantIndex];

            GameObject go = new GameObject(
                "Crowd_" + variant.name + "_" +
                cell.x + "_" + cell.y + "_" + cell.z
            );

            go.layer = gameObject.layer;
            go.hideFlags = HideFlags.DontSaveInEditor;

            go.transform.SetParent(generatedRoot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            go.AddComponent<MeshFilter>();

            MeshRenderer renderer = go.AddComponent<MeshRenderer>();

            renderer.sharedMaterial = variant.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            MaterialPropertyBlock block = new MaterialPropertyBlock();

            block.SetTexture(MainTexId, variant.sprite.texture);
            block.SetColor(ColorId, Color.white);

            block.SetFloat(
                BreathingEnabledId,
                breathingEnabled ? 1f : 0f
            );

            block.SetFloat(BreathingIntensityId, breathingIntensity);
            block.SetFloat(BreathingSpeedId, breathingSpeed);

            block.SetVector(
                BreathingDirectionId,
                new Vector4(
                    breathingDirection.x,
                    breathingDirection.y,
                    breathingDirection.z,
                    0f
                )
            );

            renderer.SetPropertyBlock(block);

            Sprite3DOutlineToggle outlineToggle =
                go.AddComponent<Sprite3DOutlineToggle>();

            outlineToggle.SetAffectOtherOutlines(crowdAffectOtherOutlines);
            outlineToggle.SetOutlineEnabled(crowdOutlineEnabled);

            Vector3 cellMin = new Vector3(
                cell.x * cellSize,
                cell.y * cellSize,
                cell.z * cellSize
            );

            Bounds cellBounds = new Bounds(
                cellMin + Vector3.one * (cellSize * 0.5f),
                Vector3.one * cellSize
            );

            return new CrowdChunk
            {
                variantIndex = variantIndex,
                cell = cell,
                cellBounds = cellBounds,

                mesh = new Mesh
                {
                    name = go.name + "_Mesh",
                    indexFormat = IndexFormat.UInt32,
                    hideFlags = HideFlags.DontSaveInEditor
                },

                renderer = renderer
            };
        }

        private void BuildChunkMesh(CrowdChunk chunk)
        {
            int count = chunk.instances.Count;
            int vertexCount = count * 4;

            Vector3[] vertices = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];

            List<Vector4> breathingData =
                new List<Vector4>(vertexCount);

            Color[] vertexColors = new Color[vertexCount];
            int[] indices = new int[count * 6];

            Sprite sprite = sprites[chunk.variantIndex].sprite;

            Rect rect = sprite.textureRect;
            Texture texture = sprite.texture;

            float u0 = rect.xMin / texture.width;
            float u1 = rect.xMax / texture.width;
            float v0 = rect.yMin / texture.height;
            float v1 = rect.yMax / texture.height;

            Bounds localBounds =
                new Bounds(chunk.instances[0].basePosition, Vector3.zero);

            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                int t = i * 6;

                SpriteInstance instance = chunk.instances[i];

                // LateUpdate will orient the quad toward the active camera.
                vertices[v] = instance.basePosition;
                vertices[v + 1] = instance.basePosition;
                vertices[v + 2] = instance.basePosition;
                vertices[v + 3] = instance.basePosition;

                uvs[v] = new Vector2(u0, v0);
                uvs[v + 1] = new Vector2(u0, v1);
                uvs[v + 2] = new Vector2(u1, v1);
                uvs[v + 3] = new Vector2(u1, v0);

                vertexColors[v] = instance.tint;
                vertexColors[v + 1] = instance.tint;
                vertexColors[v + 2] = instance.tint;
                vertexColors[v + 3] = instance.tint;

                Vector4 spriteBreathingData = new Vector4(
                    instance.basePosition.x,
                    instance.basePosition.y,
                    instance.basePosition.z,
                    instance.phase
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

                // Conservative sphere around the planting point.
                float radius = Mathf.Sqrt(
                    instance.halfSize.x * instance.halfSize.x +
                    instance.halfSize.y * instance.halfSize.y
                );

                float maxBreathingAxis = Mathf.Max(
                    Mathf.Abs(breathingDirection.x),
                    Mathf.Abs(breathingDirection.y),
                    Mathf.Abs(breathingDirection.z)
                );

                float breathingExpansion = breathingEnabled
                    ? radius * breathingIntensity * maxBreathingAxis
                    : 0f;

                radius += breathingExpansion + cullingBoundsPadding;

                Bounds spriteBounds = new Bounds(
                    instance.basePosition,
                    Vector3.one * (radius * 2f)
                );

                localBounds.Encapsulate(spriteBounds);
            }

            chunk.localBounds = localBounds;
            chunk.vertices = vertices;

            chunk.mesh.Clear();
            chunk.mesh.indexFormat = IndexFormat.UInt32;

            chunk.mesh.vertices = vertices;
            chunk.mesh.uv = uvs;
            chunk.mesh.SetUVs(1, breathingData);
            chunk.mesh.colors = vertexColors;

            chunk.mesh.SetIndices(
                indices,
                MeshTopology.Triangles,
                0,
                false
            );

            chunk.mesh.bounds = localBounds;
            chunk.mesh.MarkDynamic();

            MeshFilter filter =
                chunk.renderer.GetComponent<MeshFilter>();

            filter.sharedMesh = chunk.mesh;

            chunk.renderer.localBounds = localBounds;
        }

        private bool BuildSurfaceTriangleCache(Mesh mesh)
        {
            if (!mesh.isReadable)
            {
                Debug.LogError(
                    "[SpriteCrowdGenerator] Source mesh '" + mesh.name +
                    "' is not CPU-readable (Read/Write is disabled in the model importer). " +
                    "Enable Read/Write on the source asset.",
                    this
                );

                return false;
            }

            Vector3[] vertices = mesh.vertices;

            List<SurfaceTriangle> triangles =
                new List<SurfaceTriangle>();

            totalSurfaceArea = 0f;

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

                    if (ia >= vertices.Length ||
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

                    totalSurfaceArea += area;

                    triangles.Add(new SurfaceTriangle
                    {
                        a = a,
                        b = b,
                        c = c,

                        normal = Vector3.Cross(
                            b - a,
                            c - a
                        ).normalized,

                        cumulativeArea = totalSurfaceArea
                    });
                }
            }

            surfaceTriangles = triangles.ToArray();

            return surfaceTriangles.Length > 0 &&
                   totalSurfaceArea > 0f;
        }

        private void SampleSurface(
            System.Random random,
            out Vector3 localPosition,
            out Vector3 worldNormal)
        {
            float sample =
                (float)random.NextDouble() * totalSurfaceArea;

            int low = 0;
            int high = surfaceTriangles.Length - 1;

            while (low < high)
            {
                int middle = (low + high) >> 1;

                if (sample <= surfaceTriangles[middle].cumulativeArea)
                    high = middle;
                else
                    low = middle + 1;
            }

            SurfaceTriangle triangle = surfaceTriangles[low];

            float root = Mathf.Sqrt((float)random.NextDouble());
            float v = (float)random.NextDouble();

            float wa = 1f - root;
            float wb = root * (1f - v);
            float wc = root * v;

            localPosition =
                triangle.a * wa +
                triangle.b * wb +
                triangle.c * wc;

            worldNormal = transform.localToWorldMatrix.inverse.transpose
                .MultiplyVector(triangle.normal)
                .normalized;
        }

        private static Bounds TransformBounds(
            Matrix4x4 matrix,
            Bounds localBounds)
        {
            Vector3 center =
                matrix.MultiplyPoint3x4(localBounds.center);

            Vector3 extents = localBounds.extents;

            Vector3 axisX = matrix.MultiplyVector(
                new Vector3(extents.x, 0f, 0f)
            );

            Vector3 axisY = matrix.MultiplyVector(
                new Vector3(0f, extents.y, 0f)
            );

            Vector3 axisZ = matrix.MultiplyVector(
                new Vector3(0f, 0f, extents.z)
            );

            Vector3 worldExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z)
            );

            return new Bounds(center, worldExtents * 2f);
        }

        private bool HasValidVariant()
        {
            if (sprites == null)
                return false;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteVariant entry = sprites[i];

                if (entry != null &&
                    entry.sprite != null &&
                    entry.material != null &&
                    entry.weight > 0f)
                    return true;
            }

            return false;
        }

        private int PickSpriteIndex(System.Random random)
        {
            float total = 0f;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteVariant entry = sprites[i];

                if (entry != null &&
                    entry.sprite != null &&
                    entry.material != null)
                {
                    total += Mathf.Max(0f, entry.weight);
                }
            }

            if (total <= 0f)
                return -1;

            float value = (float)random.NextDouble() * total;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteVariant entry = sprites[i];

                if (entry == null ||
                    entry.sprite == null ||
                    entry.material == null)
                    continue;

                value -= Mathf.Max(0f, entry.weight);

                if (value <= 0f)
                    return i;
            }

            return -1;
        }

        private float PickScale(System.Random random)
        {
            if (scales == null || scales.Count == 0)
                return 1f;

            ScaleVariation entry = scales[random.Next(scales.Count)];

            if (entry == null)
                return 1f;

            float min = Mathf.Max(
                0.001f,
                Mathf.Min(entry.min, entry.max)
            );

            float max = Mathf.Max(
                min,
                Mathf.Max(entry.min, entry.max)
            );

            return Mathf.Lerp(
                min,
                max,
                (float)random.NextDouble()
            );
        }

        private Color PickColor(System.Random random)
        {
            if (colors == null || colors.Count == 0)
                return Color.white;

            float total = 0f;

            for (int i = 0; i < colors.Count; i++)
            {
                if (colors[i] != null)
                    total += Mathf.Max(0f, colors[i].weight);
            }

            if (total <= 0f)
                return Color.white;

            float value = (float)random.NextDouble() * total;

            for (int i = 0; i < colors.Count; i++)
            {
                ColorVariation entry = colors[i];

                if (entry == null)
                    continue;

                value -= Mathf.Max(0f, entry.weight);

                if (value <= 0f)
                    return entry.color;
            }

            return Color.white;
        }

        public int GetChunkCount()
        {
            return chunks.Count;
        }

        public int GetGeneratedInstanceCount()
        {
            int total = 0;

            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunks[i] != null)
                    total += chunks[i].instances.Count;
            }

            return total;
        }

        [ContextMenu("Clear Generated Crowd")]
        public void ClearGenerated()
        {
            if (isGenerating)
                return;

            ClearGeneratedInternal();

            generatedChunkSize = -1f;
            generatedInstanceCount = -1;
            generatedSeed = int.MinValue;
        }

        private void ClearGeneratedInternal()
        {
            ClearGeneratedObjects(Application.isPlaying);
        }

        private void ClearGeneratedImmediate()
        {
            ClearGeneratedObjects(true);

            generatedChunkSize = -1f;
            generatedInstanceCount = -1;
            generatedSeed = int.MinValue;
        }

        private void ClearGeneratedObjects(bool immediate)
        {
            // Recover the root after a domain reload.
            if (generatedRoot == null)
            {
                Transform existing = transform.Find(generatedRootName);

                if (existing != null)
                    generatedRoot = existing;
            }

            for (int i = 0; i < chunks.Count; i++)
            {
                CrowdChunk chunk = chunks[i];

                if (chunk == null || chunk.mesh == null)
                    continue;

                if (immediate)
                    DestroyImmediate(chunk.mesh);
                else
                    Destroy(chunk.mesh);
            }

            chunks.Clear();
            chunkLookup.Clear();

            if (generatedRoot != null)
            {
                if (immediate)
                    DestroyImmediate(generatedRoot.gameObject);
                else
                    Destroy(generatedRoot.gameObject);
            }

            generatedRoot = null;
        }
    }
}
