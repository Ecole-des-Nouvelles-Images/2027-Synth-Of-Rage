using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.SRP
{
    public class Sprite3DDepthFeature : ScriptableRendererFeature
    {
        // ================================================================
        // SETTINGS
        // ================================================================

        [System.Serializable]
        public class Settings
        {
            [FormerlySerializedAs("layerMask")]
            [Tooltip(
                "Only Sprite3D objects on these layers are included."
            )]
            public LayerMask LayerMask = ~0;

            [FormerlySerializedAs("injectionPoint")]
            [Tooltip(
                "Capture Sprite3D depth after opaque rendering and BEFORE the transparent queue. " +
                "LightShaft materials sample this texture during their transparent forward pass."
            )]
            public RenderPassEvent InjectionPoint =
                RenderPassEvent.AfterRenderingOpaques;
        }

        [FormerlySerializedAs("settings")] public Settings Parameters = new Settings();

        private Sprite3DDepthPass _pass;

        // ================================================================
        // CREATE
        // ================================================================

        public override void Create()
        {
            _pass = new Sprite3DDepthPass(Parameters.LayerMask)
            {
                renderPassEvent = Parameters.InjectionPoint
            };
        }

        // ================================================================
        // ADD RENDER PASSES
        // ================================================================

        public override void AddRenderPasses(
            ScriptableRenderer renderer,
            ref RenderingData renderingData
        )
        {
            if (_pass == null)
                return;

            _pass.SetLayerMask(
                Parameters.LayerMask
            );

            _pass.renderPassEvent =
                Parameters.InjectionPoint;

            renderer.EnqueuePass(_pass);
        }

        // ================================================================
        // PASS
        // ================================================================

        private class Sprite3DDepthPass : ScriptableRenderPass
        {
            // ============================================================
            // TAGS
            // ============================================================

            private static readonly ShaderTagId _sceneDepthShaderTag =
                new ShaderTagId(
                    "SpriteSceneDepth"
                );

            private static readonly ShaderTagId _outlineDepthShaderTag =
                new ShaderTagId(
                    "SpriteOutlineDepth"
                );

            private static readonly ShaderTagId _outlineOccluderDepthShaderTag =
                new ShaderTagId(
                    "SpriteOutlineOccluderDepth"
                );

            private static readonly ShaderTagId _outlineSurfaceDataShaderTag =
                new ShaderTagId(
                    "OutlineSurfaceData"
                );

            // ============================================================
            // GLOBAL TEXTURES
            // ============================================================

            private static readonly int _sceneDepthTextureID =
                Shader.PropertyToID(
                    "_Sprite3DSceneDepthTexture"
                );

            private static readonly int _outlineDepthTextureID =
                Shader.PropertyToID(
                    "_Sprite3DDepthTexture"
                );

            private static readonly int _outlineOccluderDepthTextureID =
                Shader.PropertyToID(
                    "_Sprite3DOutlineOccluderDepthTexture"
                );

            private static readonly int _surfaceLocalPositionTextureID =
                Shader.PropertyToID("_OutlineSurfaceLocalPositionTexture");

            private static readonly int _surfaceLocalNormalTextureID =
                Shader.PropertyToID("_OutlineSurfaceLocalNormalTexture");

            private static readonly int _surfaceWorldNormalTextureID =
                Shader.PropertyToID("_OutlineSurfaceWorldNormalTexture");

            private LayerMask _layerMask;

            // ============================================================
            // PASS DATA
            // ============================================================

            private class PassData
            {
                public RendererListHandle RendererList;

                public float ClearValue;
            }

            private sealed class SurfaceDataPassData
            {
                public RendererListHandle RendererList;
            }

            // ============================================================
            // CONSTRUCTOR
            // ============================================================

            public Sprite3DDepthPass(
                LayerMask layerMask
            )
            {
                this._layerMask = layerMask;
            }

            // ============================================================
            // LAYER
            // ============================================================

            public void SetLayerMask(
                LayerMask newLayerMask
            )
            {
                _layerMask = newLayerMask;
            }

            // ============================================================
            // RECORD GRAPH
            // ============================================================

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

                // ========================================================
                // BASE DESCRIPTOR
                // ========================================================

                RenderTextureDescriptor baseDescriptor =
                    cameraData.cameraTargetDescriptor;

                baseDescriptor.msaaSamples = 1;
                baseDescriptor.depthBufferBits = 0;

                // ========================================================
                // SCENE DEPTH TEXTURE
                // ========================================================
                //
                // R32 FLOAT.
                //
                // Stocke directement la profondeur linéaire en unités
                // Unity pour le tri des Sprite3D.
                // ========================================================

                RenderTextureDescriptor sceneDepthDescriptor =
                    baseDescriptor;

                sceneDepthDescriptor.graphicsFormat =
                    GraphicsFormat.R32_SFloat;

                TextureHandle sceneDepthTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph,
                        sceneDepthDescriptor,
                        "_Sprite3DSceneDepthTexture",
                        false
                    );

                // Hardware depth attachment: resolves the nearest Sprite3D
                // deterministically, without relying on floating-point blending.
                RenderTextureDescriptor sceneDepthBufferDescriptor =
                    baseDescriptor;

                sceneDepthBufferDescriptor.graphicsFormat =
                    GraphicsFormat.None;

                sceneDepthBufferDescriptor.depthStencilFormat =
                    GraphicsFormat.D32_SFloat;

                sceneDepthBufferDescriptor.depthBufferBits = 32;

                TextureHandle sceneDepthBuffer =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph,
                        sceneDepthBufferDescriptor,
                        "_Sprite3DSceneDepthHardware",
                        true
                    );

                // ========================================================
                // OUTLINE DEPTH TEXTURE
                // ========================================================
                //
                // R16 FLOAT.
                //
                // Cette texture reste normalisée 0-1 car le shader
                // Outline existant attend ce format.
                // ========================================================

                RenderTextureDescriptor outlineDepthDescriptor =
                    baseDescriptor;

                outlineDepthDescriptor.graphicsFormat =
                    GraphicsFormat.R16_SFloat;

                TextureHandle outlineDepthTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph,
                        outlineDepthDescriptor,
                        "_Sprite3DDepthTexture",
                        false
                    );

                // ========================================================
                // OUTLINE OCCLUDER DEPTH TEXTURE
                // ========================================================
                //
                // R32 FLOAT.
                //
                // Stocke la profondeur linéaire des Sprite3D autorisés
                // à masquer les outlines situés derrière eux.
                //
                // Cette texture est indépendante de la texture
                // Sprite3DDepthTexture utilisée pour générer les
                // outlines des sprites.
                // ========================================================

                RenderTextureDescriptor outlineOccluderDescriptor =
                    baseDescriptor;

                outlineOccluderDescriptor.graphicsFormat =
                    GraphicsFormat.R32_SFloat;

                TextureHandle outlineOccluderDepthTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph,
                        outlineOccluderDescriptor,
                        "_Sprite3DOutlineOccluderDepthTexture",
                        false
                    );

                // ========================================================
                // CLEAR VALUES
                // ========================================================

                float sceneDepthClearValue =
                    cameraData.camera.farClipPlane + 1.0f;

                float outlineOccluderClearValue =
                    cameraData.camera.farClipPlane + 1.0f;

                // ========================================================
                // ALL SPRITE3D SCENE DEPTH
                // ========================================================

                RecordSceneDepthPass(
                    renderGraph,
                    renderingData,
                    cameraData,
                    lightData,
                    sceneDepthTexture,
                    sceneDepthBuffer,
                    sceneDepthClearValue
                );

                // ========================================================
                // OUTLINE-ENABLED SPRITE3D DEPTH
                // ========================================================
                //
                // Seuls les Sprite3D ayant _SpriteOutlineEnabled = 1
                // participent à cette texture.
                // ========================================================

                RecordDepthPass(
                    renderGraph,
                    renderingData,
                    cameraData,
                    lightData,
                    _outlineDepthShaderTag,
                    outlineDepthTexture,
                    _outlineDepthTextureID,
                    "Sprite3D Outline Depth",
                    1.0f
                );

                // ========================================================
                // SPRITE3D OUTLINE OCCLUDER DEPTH
                // ========================================================
                //
                // Indépendant de l'activation de leur propre outline.
                //
                // Les Sprite3D ayant :
                //
                // _SpriteOutlineOcclusionEnabled = 1
                //
                // peuvent masquer les outlines situés derrière eux.
                //
                // Le shader applique également le seuil alpha configuré.
                // ========================================================

                RecordDepthPass(
                    renderGraph,
                    renderingData,
                    cameraData,
                    lightData,
                    _outlineOccluderDepthShaderTag,
                    outlineOccluderDepthTexture,
                    _outlineOccluderDepthTextureID,
                    "Sprite3D Outline Occluder Depth",
                    outlineOccluderClearValue
                );

                // ========================================================
                // OBJECT-SPACE SURFACE DATA
                // ========================================================
                // Captures local position and local/world geometric normals
                // for the visible Mesh3D + Sprite3D surface. A private depth
                // attachment resolves visibility between both renderer types.
                // ========================================================

                RenderTextureDescriptor surfaceDescriptor = baseDescriptor;
                surfaceDescriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                surfaceDescriptor.depthStencilFormat = GraphicsFormat.None;
                surfaceDescriptor.depthBufferBits = 0;

                TextureHandle surfaceLocalPositionTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph, surfaceDescriptor,
                        "_OutlineSurfaceLocalPositionTexture",
                        true);

                TextureHandle surfaceLocalNormalTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph, surfaceDescriptor,
                        "_OutlineSurfaceLocalNormalTexture",
                        true);

                TextureHandle surfaceWorldNormalTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph, surfaceDescriptor,
                        "_OutlineSurfaceWorldNormalTexture",
                        true);

                RenderTextureDescriptor surfaceDepthDescriptor = baseDescriptor;
                surfaceDepthDescriptor.graphicsFormat = GraphicsFormat.None;
                surfaceDepthDescriptor.depthStencilFormat = GraphicsFormat.D32_SFloat;
                surfaceDepthDescriptor.depthBufferBits = 32;

                TextureHandle surfaceDepthTexture =
                    UniversalRenderer.CreateRenderGraphTexture(
                        renderGraph, surfaceDepthDescriptor,
                        "_OutlineSurfaceDataDepth",
                        true);

                RecordSurfaceDataPass(
                    renderGraph,
                    renderingData,
                    cameraData,
                    lightData,
                    surfaceLocalPositionTexture,
                    surfaceLocalNormalTexture,
                    surfaceWorldNormalTexture,
                    surfaceDepthTexture
                );
            }


            // ================================================================
            // RECORD OBJECT-SPACE SURFACE DATA
            // ================================================================

            private void RecordSurfaceDataPass(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                TextureHandle localPositionTexture,
                TextureHandle localNormalTexture,
                TextureHandle worldNormalTexture,
                TextureHandle depthTexture
            )
            {
                DrawingSettings drawingSettings =
                    RenderingUtils.CreateDrawingSettings(
                        _outlineSurfaceDataShaderTag,
                        renderingData,
                        cameraData,
                        lightData,
                        SortingCriteria.CommonOpaque
                    );

                FilteringSettings filteringSettings =
                    new FilteringSettings(
                        RenderQueueRange.all,
                        _layerMask
                    );

                RendererListParams rendererListParams =
                    new RendererListParams(
                        renderingData.cullResults,
                        drawingSettings,
                        filteringSettings
                    );

                using var builder =
                    renderGraph.AddRasterRenderPass(
                        "Outline - Capture Object Space Surface Data",
                        out SurfaceDataPassData passData);
                passData.RendererList =
                    renderGraph.CreateRendererList(rendererListParams);

                builder.UseRendererList(passData.RendererList);

                builder.SetRenderAttachment(localPositionTexture, 0);
                builder.SetRenderAttachment(localNormalTexture, 1);
                builder.SetRenderAttachment(worldNormalTexture, 2);
                builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.Write);

                builder.SetGlobalTextureAfterPass(
                    localPositionTexture, _surfaceLocalPositionTextureID);
                builder.SetGlobalTextureAfterPass(
                    localNormalTexture, _surfaceLocalNormalTextureID);
                builder.SetGlobalTextureAfterPass(
                    worldNormalTexture, _surfaceWorldNormalTextureID);

                builder.AllowPassCulling(false);

                builder.SetRenderFunc(
                    static (SurfaceDataPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.ClearRenderTarget(
                            RTClearFlags.All,
                            Color.clear,
                            1.0f,
                            0
                        );
                        context.cmd.DrawRendererList(data.RendererList);
                    }
                );
            }

            // ================================================================
            // RECORD SPRITE SCENE DEPTH
            // ================================================================

            private void RecordSceneDepthPass(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                TextureHandle colorTexture,
                TextureHandle depthTexture,
                float clearValue
            )
            {
                DrawingSettings drawingSettings =
                    RenderingUtils.CreateDrawingSettings(
                        _sceneDepthShaderTag,
                        renderingData,
                        cameraData,
                        lightData,
                        SortingCriteria.CommonOpaque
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

                using var builder =
                    renderGraph.AddRasterRenderPass(
                        "Sprite3D Scene Depth",
                        out PassData passData);
                passData.RendererList =
                    renderGraph.CreateRendererList(rendererListParams);

                passData.ClearValue = clearValue;

                builder.UseRendererList(passData.RendererList);

                builder.SetRenderAttachment(
                    colorTexture,
                    0
                );

                // ZTest LEqual + ZWrite On in SpriteSceneDepth.
                builder.SetRenderAttachmentDepth(
                    depthTexture
                );

                builder.SetGlobalTextureAfterPass(
                    colorTexture,
                    _sceneDepthTextureID
                );

                builder.AllowPassCulling(false);

                builder.SetRenderFunc(
                    static (PassData data, RasterGraphContext context) =>
                    {
                        Color clearColor =
                            new Color(data.ClearValue, 0f, 0f, 1f);

                        context.cmd.ClearRenderTarget(
                            RTClearFlags.All,
                            clearColor,
                            SystemInfo.usesReversedZBuffer ? 0f : 1f,
                            0
                        );

                        context.cmd.DrawRendererList(data.RendererList);
                    }
                );
            }

            // ================================================================
            // RECORD DEPTH PASS
            // ================================================================

            private void RecordDepthPass(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                ShaderTagId shaderTag,
                TextureHandle targetTexture,
                int globalTextureID,
                string passStringName,
                float clearValue
            )
            {
                // ========================================================
                // SORT
                // ========================================================

                SortingCriteria sortingCriteria =
                    SortingCriteria.CommonTransparent;

                // ========================================================
                // DRAW SETTINGS
                // ========================================================

                DrawingSettings drawingSettings =
                    RenderingUtils.CreateDrawingSettings(
                        shaderTag,
                        renderingData,
                        cameraData,
                        lightData,
                        sortingCriteria
                    );

                // ========================================================
                // FILTER
                // ========================================================

                FilteringSettings filteringSettings =
                    new FilteringSettings(
                        RenderQueueRange.transparent,
                        _layerMask
                    );

                // ========================================================
                // RENDERER LIST
                // ========================================================

                RendererListParams rendererListParams =
                    new RendererListParams(
                        renderingData.cullResults,
                        drawingSettings,
                        filteringSettings
                    );

                // ========================================================
                // RENDER GRAPH PASS
                // ========================================================

                using var builder =
                    renderGraph.AddRasterRenderPass<PassData>(
                        passStringName,
                        out var passData
                    );
                passData.RendererList =
                    renderGraph.CreateRendererList(
                        rendererListParams
                    );

                passData.ClearValue =
                    clearValue;

                builder.UseRendererList(
                    passData.RendererList
                );

                builder.SetRenderAttachment(
                    targetTexture,
                    0
                );

                builder.SetGlobalTextureAfterPass(
                    targetTexture,
                    globalTextureID
                );

                builder.AllowPassCulling(false);

                builder.SetRenderFunc(
                    static (
                        PassData data,
                        RasterGraphContext context
                    ) =>
                    {
                        // =============================================
                        // CLEAR
                        // =============================================

                        Color clearColor =
                            new Color(
                                data.ClearValue,
                                0.0f,
                                0.0f,
                                1.0f
                            );

                        context.cmd.ClearRenderTarget(
                            false,
                            true,
                            clearColor
                        );

                        // =============================================
                        // DRAW
                        // =============================================

                        context.cmd.DrawRendererList(
                            data.RendererList
                        );
                    }
                );
            }
        }
    }
}
