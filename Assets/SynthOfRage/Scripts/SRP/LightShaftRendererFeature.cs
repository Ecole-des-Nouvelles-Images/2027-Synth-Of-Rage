using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace SynthOfRage.Scripts.SRP
{
    /// <summary>
    /// Draws LightShaft materials in a dedicated URP pass.
    /// Sprite3DDepthFeature must run earlier so its global depth texture
    /// is available when the LightShaft shader executes.
    /// </summary>
    public class LightShaftRendererFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            [Tooltip("Only LightShaft renderers on these layers are drawn.")]
            public LayerMask layerMask = ~0;

            [Tooltip("Keep this after Sprite3DDepthFeature (normally BeforeRenderingTransparents).")]
            public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingTransparents;
        }

        public Settings settings = new Settings();

        private LightShaftPass pass;

        public override void Create()
        {
            pass = new LightShaftPass(settings.layerMask)
            {
                renderPassEvent = settings.injectionPoint
            };
        }

        public override void AddRenderPasses(
            ScriptableRenderer renderer,
            ref RenderingData renderingData
        )
        {
            if (pass == null)
                return;

            // Preview cameras do not need scene LightShaft rendering.
            if (renderingData.cameraData.cameraType == CameraType.Preview)
                return;

            pass.SetLayerMask(settings.layerMask);
            pass.renderPassEvent = settings.injectionPoint;
            renderer.EnqueuePass(pass);
        }

        private sealed class LightShaftPass : ScriptableRenderPass
        {
            private static readonly ShaderTagId LightShaftShaderTag =
                new ShaderTagId("LightShaft");

            private sealed class PassData
            {
                public RendererListHandle rendererList;
            }

            private LayerMask layerMask;

            public LightShaftPass(LayerMask layerMask)
            {
                this.layerMask = layerMask;
            }

            public void SetLayerMask(LayerMask value)
            {
                layerMask = value;
            }

            public override void RecordRenderGraph(
                RenderGraph renderGraph,
                ContextContainer frameData
            )
            {
                UniversalRenderingData renderingData =
                    frameData.Get<UniversalRenderingData>();

                UniversalCameraData cameraData =
                    frameData.Get<UniversalCameraData>();

                UniversalLightData lightData =
                    frameData.Get<UniversalLightData>();

                UniversalResourceData resourceData =
                    frameData.Get<UniversalResourceData>();

                DrawingSettings drawingSettings =
                    RenderingUtils.CreateDrawingSettings(
                        LightShaftShaderTag,
                        renderingData,
                        cameraData,
                        lightData,
                        SortingCriteria.CommonTransparent
                    );

                FilteringSettings filteringSettings =
                    new FilteringSettings(
                        RenderQueueRange.transparent,
                        layerMask
                    );

                RendererListParams rendererListParams =
                    new RendererListParams(
                        renderingData.cullResults,
                        drawingSettings,
                        filteringSettings
                    );

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Light Shafts",
                    out PassData passData))
                {
                    passData.rendererList =
                        renderGraph.CreateRendererList(rendererListParams);

                    builder.UseRendererList(passData.rendererList);

                    // Blend additively into the camera color target while
                    // retaining opaque depth testing (ZTest LEqual in shader).
                    builder.SetRenderAttachment(
                        resourceData.activeColorTexture,
                        0,
                        AccessFlags.ReadWrite
                    );

                    builder.SetRenderAttachmentDepth(
                        resourceData.activeDepthTexture,
                        AccessFlags.Read
                    );

                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc(
                        static (PassData data, RasterGraphContext context) =>
                        {
                            context.cmd.DrawRendererList(data.rendererList);
                        }
                    );
                }
            }
        }
    }
}
