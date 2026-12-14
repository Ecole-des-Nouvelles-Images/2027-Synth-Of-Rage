using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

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
            [FormerlySerializedAs("layerMask")] [Tooltip("Only LightShaft renderers on these layers are drawn.")]
            public LayerMask LayerMask = ~0;

            [FormerlySerializedAs("injectionPoint")] [Tooltip("Keep this after Sprite3DDepthFeature (normally BeforeRenderingTransparent).")]
            public RenderPassEvent InjectionPoint = RenderPassEvent.BeforeRenderingTransparents;
        }

        [FormerlySerializedAs("settings")] public Settings Parameters = new Settings();

        private LightShaftPass _pass;

        public override void Create()
        {
            _pass = new LightShaftPass(Parameters.LayerMask)
            {
                renderPassEvent = Parameters.InjectionPoint
            };
        }

        public override void AddRenderPasses(
            ScriptableRenderer renderer,
            ref RenderingData renderingData
        )
        {
            if (_pass == null)
                return;

            // Preview cameras do not need scene LightShaft rendering.
            if (renderingData.cameraData.cameraType == CameraType.Preview)
                return;

            _pass.SetLayerMask(Parameters.LayerMask);
            _pass.renderPassEvent = Parameters.InjectionPoint;
            renderer.EnqueuePass(_pass);
        }

        private sealed class LightShaftPass : ScriptableRenderPass
        {
            private static readonly ShaderTagId _lightShaftShaderTag =
                new ShaderTagId("LightShaft");

            private sealed class PassData
            {
                public RendererListHandle RendererList;
            }

            private LayerMask _layerMask;

            public LightShaftPass(LayerMask layerMask)
            {
                this._layerMask = layerMask;
            }

            public void SetLayerMask(LayerMask value)
            {
                _layerMask = value;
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
                        _lightShaftShaderTag,
                        renderingData,
                        cameraData,
                        lightData,
                        SortingCriteria.CommonTransparent
                    );

                FilteringSettings filteringSettings =
                    new FilteringSettings(
                        RenderQueueRange.transparent,
                        _layerMask
                    );

                RendererListParams rendererListParams =
                    new RendererListParams(
                        renderingData.cullResults,
                        drawingSettings,
                        filteringSettings
                    );

                using var builder = renderGraph.AddRasterRenderPass("Light Shafts", out PassData passData);
                passData.RendererList =
                    renderGraph.CreateRendererList(rendererListParams);

                builder.UseRendererList(passData.RendererList);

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
                        context.cmd.DrawRendererList(data.RendererList);
                    }
                );
            }
        }
    }
}
