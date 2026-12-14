using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.SRP
{
    public class ToonOutlineRendererFeature : ScriptableRendererFeature
    {
        // ================================================================
        // SETTINGS
        // ================================================================

        [System.Serializable]
        public class Settings
        {
            [FormerlySerializedAs("outlineMaterial")] [Header("Outline")]
            public Material OutlineMaterial;

            [FormerlySerializedAs("materialPassIndex")] [Min(0)]
            public int MaterialPassIndex;

            [FormerlySerializedAs("injectionPoint")] [Header("Rendering")]
            public RenderPassEvent InjectionPoint =
                RenderPassEvent.BeforeRenderingPostProcessing;
        }

        [FormerlySerializedAs("settings")] [SerializeField]
        private Settings _settings = new Settings();

        private ToonOutlineRenderPass _outlinePass;

        // ================================================================
        // SHADER GLOBAL TEXTURES
        // ================================================================

        private static readonly int _sprite3DDepthTextureID =
            Shader.PropertyToID("_Sprite3DDepthTexture");

        private static readonly int _sprite3DOutlineOccluderDepthTextureID =
            Shader.PropertyToID("_Sprite3DOutlineOccluderDepthTexture");

        private static readonly int _outlineSurfaceLocalPositionTextureID =
            Shader.PropertyToID("_OutlineSurfaceLocalPositionTexture");

        private static readonly int _outlineSurfaceLocalNormalTextureID =
            Shader.PropertyToID("_OutlineSurfaceLocalNormalTexture");

        private static readonly int _outlineSurfaceWorldNormalTextureID =
            Shader.PropertyToID("_OutlineSurfaceWorldNormalTexture");

        // ================================================================
        // CREATE
        // ================================================================

        public override void Create()
        {
            _outlinePass = new ToonOutlineRenderPass();

            _outlinePass.renderPassEvent =
                _settings.InjectionPoint;
        }

        // ================================================================
        // ADD RENDER PASSES
        // ================================================================

        public override void AddRenderPasses(
            ScriptableRenderer renderer,
            ref RenderingData renderingData)
        {
            if (_outlinePass == null)
                return;

            CameraData cameraData = renderingData.cameraData;

            // Ignore preview and reflection cameras.
            if (cameraData.cameraType is CameraType.Preview or CameraType.Reflection)
            {
                return;
            }

            if (_settings.OutlineMaterial == null)
                return;

            if (/*settings.MaterialPassIndex < 0 ||*/ _settings.MaterialPassIndex >= _settings.OutlineMaterial.passCount) // TODO: Expression always false ?
            {
                UnityEngine.Debug.LogWarning(
                    "[ToonOutlineRendererFeature] Invalid material pass index.",
                    this);

                return;
            }

            _outlinePass.Setup(
                _settings.OutlineMaterial,
                _settings.MaterialPassIndex
            );

            _outlinePass.renderPassEvent =
                _settings.InjectionPoint;

            // The Outline shader samples the camera depth texture.
            _outlinePass.ConfigureInput(
                ScriptableRenderPassInput.Depth
            );

            // Request an intermediate color texture.
            _outlinePass.requiresIntermediateTexture = true;

            renderer.EnqueuePass(_outlinePass);
        }

        // ================================================================
        // RENDER PASS
        // ================================================================

        private sealed class ToonOutlineRenderPass : ScriptableRenderPass
        {
            private const string CopyPassName =
                "Toon Outline - Copy Camera Color";

            private const string OutlinePassName =
                "Toon Outline - Combined Mesh Sprite Depth Outline";

            private Material _outlineMaterial;
            private int _materialPassIndex;

            // ============================================================
            // PASS DATA
            // ============================================================

            private sealed class PassData
            {
                public TextureHandle Source;
                public Material Material;
                public int MaterialPassIndex;
            }

            // ============================================================
            // SETUP
            // ============================================================

            public void Setup(
                Material material,
                int passIndex)
            {
                _outlineMaterial = material;
                _materialPassIndex = passIndex;
            }

            // ============================================================
            // RECORD RENDER GRAPH
            // ============================================================

            public override void RecordRenderGraph(
                RenderGraph renderGraph,
                ContextContainer frameData)
            {
                if (_outlineMaterial == null)
                    return;

                UniversalResourceData resourcesData =
                    frameData.Get<UniversalResourceData>();

                // --------------------------------------------------------
                // CAMERA COLOR
                // --------------------------------------------------------

                TextureHandle source =
                    resourcesData.activeColorTexture;

                if (!source.IsValid())
                    return;

                // --------------------------------------------------------
                // CAMERA DEPTH
                //
                // Used by SampleSceneDepth() in the Outline shader.
                // --------------------------------------------------------

                TextureHandle cameraDepth =
                    resourcesData.cameraDepthTexture;

                if (!cameraDepth.IsValid())
                    return;

                // --------------------------------------------------------
                // TEMPORARY COLOR TEXTURE
                // --------------------------------------------------------

                var descriptor =
                    renderGraph.GetTextureDesc(source);

                descriptor.name =
                    "_CameraColor_ToonOutline";

                descriptor.clearBuffer = false;

                TextureHandle copiedColor =
                    renderGraph.CreateTexture(descriptor);

                // Copy the current camera color.
                renderGraph.AddCopyPass(
                    source,
                    copiedColor,
                    passName: CopyPassName
                );

                // --------------------------------------------------------
                // OUTLINE RASTER PASS
                // --------------------------------------------------------

                using (var builder =
                    renderGraph.AddRasterRenderPass(
                        OutlinePassName,
                        out PassData passData))
                {
                    passData.Source = copiedColor;
                    passData.Material = _outlineMaterial;
                    passData.MaterialPassIndex = _materialPassIndex;

                    // ----------------------------------------------------
                    // SOURCE COLOR
                    // ----------------------------------------------------

                    builder.UseTexture(
                        copiedColor
                    );

                    // ----------------------------------------------------
                    // CAMERA DEPTH
                    // ----------------------------------------------------

                    builder.UseTexture(
                        cameraDepth
                    );

                    // ----------------------------------------------------
                    // SPRITE3D OUTLINE DEPTH
                    //
                    // R16 normalized eye depth.
                    // ----------------------------------------------------

                    builder.UseGlobalTexture(
                        _sprite3DDepthTextureID
                    );

                    // ----------------------------------------------------
                    // SPRITE3D OCCLUDER DEPTH
                    //
                    // R32 linear eye depth.
                    // ----------------------------------------------------

                    builder.UseGlobalTexture(
                        _sprite3DOutlineOccluderDepthTextureID
                    );

                    // Object-space surface buffers captured by Sprite3DDepthFeature.
                    builder.UseGlobalTexture(
                        _outlineSurfaceLocalPositionTextureID
                    );

                    builder.UseGlobalTexture(
                        _outlineSurfaceLocalNormalTextureID
                    );

                    builder.UseGlobalTexture(
                        _outlineSurfaceWorldNormalTextureID
                    );

                    // ----------------------------------------------------
                    // DESTINATION CAMERA COLOR
                    // ----------------------------------------------------

                    builder.SetRenderAttachment(
                        resourcesData.activeColorTexture,
                        0
                    );

                    // ----------------------------------------------------
                    // RENDER FUNCTION
                    // ----------------------------------------------------

                    builder.SetRenderFunc(
                        (PassData data, RasterGraphContext context) =>
                        {
                            Blitter.BlitTexture(
                                context.cmd,
                                data.Source,
                                new Vector4(1f, 1f, 0f, 0f),
                                data.Material,
                                data.MaterialPassIndex
                            );
                        }
                    );
                }
            }
        }
    }
}
