namespace Game50033
{
    using System.Collections.Generic;
    using Unity.Collections;
    using UnityEngine;
    using UnityEngine.Experimental.Rendering;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.RenderGraphModule;
    using UnityEngine.Rendering.RenderGraphModule.Util;
    using UnityEngine.Rendering.Universal;

    public sealed class PixelArtRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private Vector2Int resolution = new(640, 360);
        [SerializeField] private LayerMask worldLayers = ~0;
        [SerializeField] private LayerMask toonLayers;
        [SerializeField] private LayerMask spriteLayers;
        [Tooltip("Weapon sprite layers using obstacle-only depth. Keep these within Sprite Layers.")]
        [SerializeField] private LayerMask weaponLayers;
        [Tooltip("Visible world layers that never occlude weapon sprites.")]
        [SerializeField] private LayerMask floorLayers;
        [Tooltip("Transparent world effects drawn before upscale. Exclude these layers from the renderer's Transparent Layer Mask.")]
        [SerializeField] private LayerMask transparentWorldLayers;
        [SerializeField] private Shader toonOverrideShader;
        [SerializeField] private Material edgeDetectMat;
        [SerializeField] private Material worldOutlineMat;
        [SerializeField] private PixelWorldOutlineTuning worldOutlineTuning;
        [SerializeField] private Shader combatMeterShader;
        [SerializeField] private Shader depthCopyShader;
        [SerializeField] private Shader fireOccluderHeightShader;

        public Vector2Int Resolution => resolution;

        private PixelArtPass _pass;
        private FireLightField _fireLightField;
        private CombatMeterCompositePass _meterComposite;
        private Material _meterMaterial;
        private Material _depthCopyMaterial;
        private Material _fireOccluderMaterial;

        public override void Create()
        {
            CoreUtils.Destroy(_meterMaterial);
            CoreUtils.Destroy(_depthCopyMaterial);
            _depthCopyMaterial = depthCopyShader != null ? CoreUtils.CreateEngineMaterial(depthCopyShader) : null;
            _meterMaterial = combatMeterShader != null ? CoreUtils.CreateEngineMaterial(combatMeterShader) : null;
            _meterComposite = new CombatMeterCompositePass(_meterMaterial)
            {
                // urp resolves the scene and final post pass before drawing the screen overlay ui.
                renderPassEvent = RenderPassEvent.AfterRendering
            };
            CoreUtils.Destroy(_fireOccluderMaterial);
            _fireOccluderMaterial = fireOccluderHeightShader ? CoreUtils.CreateEngineMaterial(fireOccluderHeightShader) : null;
            _fireLightField = new FireLightField(_fireOccluderMaterial) { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques };
            RenderPipelineManager.beginCameraRendering -= ResetFireLight;
            RenderPipelineManager.beginCameraRendering += ResetFireLight;
            _pass = new PixelArtPass
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents,
                DepthCopyMaterial = _depthCopyMaterial
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            _pass.Setup(resolution, worldLayers, toonLayers, spriteLayers, weaponLayers, floorLayers, transparentWorldLayers, toonOverrideShader, edgeDetectMat, worldOutlineMat, worldOutlineTuning);
            _pass.CaptureCombatMeters = _meterMaterial != null && renderingData.cameraData.cameraType == CameraType.Game
                && CharacterCombatHud.VisibleMeterCount > 0;
            if (VolumetricFireVolume.ActiveVolumes.Count > 0)
            {
                _fireLightField.SetLayers(worldLayers.value, spriteLayers.value);
                renderer.EnqueuePass(_fireLightField);
            }
            renderer.EnqueuePass(_pass);
            if (_pass.CaptureCombatMeters) renderer.EnqueuePass(_meterComposite);
        }

        private void ResetFireLight(ScriptableRenderContext context, Camera camera) =>
            _fireLightField.BeginCamera(context, camera);

        protected override void Dispose(bool disposing)
        {
            RenderPipelineManager.beginCameraRendering -= ResetFireLight;
            Shader.SetGlobalVector("_CrescendoFireLightReceiver", Vector4.zero);
            CoreUtils.Destroy(_fireOccluderMaterial);
            CoreUtils.Destroy(_meterMaterial);
            CoreUtils.Destroy(_depthCopyMaterial);
        }

        // ==================================================
        // combat meter composite
        // ==================================================

        private sealed class CombatMeterFrame : ContextItem
        {
            internal TextureHandle Ink;
            public override void Reset() => Ink = TextureHandle.nullHandle;
        }

        private sealed class CombatMeterCompositePass : ScriptableRenderPass
        {
            private readonly Material _material;

            private sealed class PassData
            {
                internal TextureHandle Ink;
                internal TextureHandle Destination;
                internal Material Material;
            }

            internal CombatMeterCompositePass(Material material) => _material = material;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var ink = frameData.GetOrCreate<CombatMeterFrame>().Ink;
                if (!ink.IsValid()) return;

                using var builder = graph.AddRasterRenderPass<PassData>("Composite Combat Meters", out var pass);
                pass.Ink = ink;
                pass.Destination = frameData.Get<UniversalResourceData>().activeColorTexture;
                pass.Material = _material;
                builder.UseTexture(ink, AccessFlags.Read);
                builder.SetRenderAttachment(pass.Destination, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    RTHandle source = data.Ink;
                    var scale = source.useScaling ? (Vector2)source.rtHandleProperties.rtHandleScale : Vector2.one;
                    var flipY = context.GetTextureUVOrigin(data.Ink) != context.GetTextureUVOrigin(data.Destination);
                    var scaleBias = flipY ? new Vector4(scale.x, -scale.y, 0f, scale.y)
                        : new Vector4(scale.x, scale.y, 0f, 0f);
                    Blitter.BlitTexture(context.cmd, source, scaleBias, data.Material, 1);
                });
            }
        }

        // ================================================== 
        // Basically everything happens in this class
        // ================================================== 

        private sealed class PixelArtPass : ScriptableRenderPass
        {
            private Vector2Int _resolution;
            private LayerMask _worldLayers;
            private LayerMask _toonLayers;
            private LayerMask _spriteLayers;
            private LayerMask _weaponLayers;
            private LayerMask _floorLayers;
            private LayerMask _transparentWorldLayers;
            private Shader _toonOverrideShader;
            private Material _edgeDetectMat;
            private Material _worldOutlineMat;
            private PixelWorldOutlineTuning _worldOutlineTuning;
            internal bool CaptureCombatMeters { get; set; }
            internal Material DepthCopyMaterial { private get; set; }

            // ==================================================  
            // shader pass tags
            // ==================================================  

            private static readonly List<ShaderTagId> ForwardShaderTags = new()
            {
                new("SRPDefaultUnlit"),
                new("UniversalForward"),
                new("UniversalForwardOnly")
            };

            private static readonly List<ShaderTagId> MeterCoverageShaderTags = new()
            {
                new("CrescendoMeter"),
                new("SRPDefaultUnlit"),
                new("UniversalForward"),
                new("UniversalForwardOnly")
            };

            private static readonly List<ShaderTagId> DepthNormalShaderTags = new()
            {
                new("DepthNormals"),
                new("DepthNormalsOnly")
            };

            // ==================================================  
            // shader property IDs
            // ==================================================  

            private static readonly int CameraNormalsTextureId = Shader.PropertyToID("_CameraNormalsTexture");
            private static readonly int PixelArtResolutionId = Shader.PropertyToID("_PixelArtResolution");
            private static readonly int PixelArtColorTextureId = Shader.PropertyToID("_PixelArtColorTexture");
            private static readonly int PixelArtDepthTextureId = Shader.PropertyToID("_PixelArtDepthTexture");
            private static readonly MaterialPropertyBlock EdgeProperties = new();
            private static readonly MaterialPropertyBlock OutlineProperties = new();
            private static readonly int OutlineMaskId = Shader.PropertyToID("_OutlineMask");
            private static readonly int OutlineTexelSizeId = Shader.PropertyToID("_OutlineTexelSize");
            private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
            private static readonly int OutlineThresholdId = Shader.PropertyToID("_OutlineThreshold");
            private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
            private static readonly ShaderTagId OutlineMaskTag = new("PixelWorldOutline");

            // ==================================================  
            // Classes to store data for each render pass
            // ==================================================  

            private sealed class DepthCopyData
            {
                internal TextureHandle Source;
                internal TextureHandle Destination;
                internal Material Material;
            }

            private sealed class WorldPassData
            {
                internal RendererListHandle RegularRenderers;
                internal RendererListHandle ToonRenderers;
            }

            private sealed class DepthNormalPassData
            {
                internal RendererListHandle Renderers;
            }

            private sealed class EdgePassData
            {
                internal TextureHandle Color;
                internal TextureHandle Depth;
                internal TextureHandle Normals;
                internal Material Material;
                internal Vector2Int Resolution;
            }

            private sealed class OutlinePassData
            {
                internal TextureHandle Mask;
                internal Material Material;
                internal Vector2Int Resolution;
                internal Color Color;
                internal float Threshold;
                internal int Width;
            }

            private sealed class RendererPassData
            {
                internal RendererListHandle Renderers;
            }

            // ================================================== 
            // Setup
            // ================================================== 

            public void Setup(Vector2Int resolution, LayerMask worldLayers, LayerMask toonLayers, LayerMask spriteLayers, LayerMask weaponLayers, LayerMask floorLayers, LayerMask transparentWorldLayers, Shader toonOverrideShader, Material edgeDetectMat, Material worldOutlineMat, PixelWorldOutlineTuning worldOutlineTuning)
            {
                _resolution.x = Mathf.Max(1, resolution.x);
                _resolution.y = Mathf.Max(1, resolution.y);
                _worldLayers = worldLayers;
                _toonLayers = toonLayers;
                _spriteLayers = spriteLayers;
                _weaponLayers = weaponLayers;
                _floorLayers = floorLayers;
                _transparentWorldLayers = transparentWorldLayers;
                _toonOverrideShader = toonOverrideShader;
                _edgeDetectMat = edgeDetectMat;
                _worldOutlineMat = worldOutlineMat;
                _worldOutlineTuning = worldOutlineTuning;
                requiresIntermediateTexture = true;
            }

            // ==================================================  
            // Create renderer lists
            // ==================================================  

            // determine which objects to draw
            private static RendererListHandle CreateRendererList(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                int layerMask,
                Shader overrideShader = null,
                RenderQueueRange? queueRange = null)
            {
                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                    ForwardShaderTags,
                    renderingData,
                    cameraData,
                    lightData,
                    cameraData.defaultOpaqueSortFlags
                );

                if (overrideShader != null)
                {
                    drawingSettings.overrideShader = overrideShader;
                    drawingSettings.overrideShaderPassIndex = 0;
                }

                // restrict to just opaque materials and objects in the masked layers
                FilteringSettings filteringSettings = new(queueRange ?? RenderQueueRange.opaque, layerMask);
                RendererListParams rendererListParams = new(renderingData.cullResults, drawingSettings, filteringSettings);

                return renderGraph.CreateRendererList(rendererListParams);
            }

            private void UpscaleDepth(RenderGraph graph, TextureHandle source, TextureHandle destination, string name)
            {
                if (DepthCopyMaterial == null)
                {
                    graph.AddBlitPass(source, destination, Vector2.one, Vector2.zero,
                        filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest, passName: name);
                    return;
                }

                // the generic depth blit can lose world depth. declare the depth attachment explicitly
                // and copy the raw sample so both normal and reversed depth retain their original values.
                using var builder = graph.AddRasterRenderPass<DepthCopyData>(name, out var pass);
                pass.Source = source;
                pass.Destination = destination;
                pass.Material = DepthCopyMaterial;
                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachmentDepth(destination, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (DepthCopyData data, RasterGraphContext context) =>
                {
                    var flipY = context.GetTextureUVOrigin(data.Source) != context.GetTextureUVOrigin(data.Destination);
                    var scaleBias = flipY ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f);
                    Blitter.BlitTexture(context.cmd, data.Source, scaleBias, data.Material, 0);
                });
            }

            private static void RecordMeterCoverage(RenderGraph graph, UniversalRenderingData renderingData,
                UniversalCameraData cameraData, UniversalLightData lightData, string name,
                TextureHandle ink, TextureHandle depth, int layers, RenderQueueRange queue, bool includesMeters)
            {
                var drawing = RenderingUtils.CreateDrawingSettings(includesMeters ? MeterCoverageShaderTags : ForwardShaderTags,
                    renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                var filtering = new FilteringSettings(queue, layers);
                var blend = BlendState.defaultValue;
                blend.blendState0 = new RenderTargetBlendState(ColorWriteMask.All, BlendMode.Zero,
                    BlendMode.OneMinusSrcAlpha, BlendMode.Zero, BlendMode.OneMinusSrcAlpha);
                var tags = new NativeArray<ShaderTagId>(2, Allocator.Temp);
                var blocks = new NativeArray<RenderStateBlock>(2, Allocator.Temp);
                tags[0] = new ShaderTagId("Ink");
                tags[1] = ShaderTagId.none;
                blocks[0] = new RenderStateBlock(RenderStateMask.Nothing);
                // preserve shader clipping and culling, using the completed sprite or obstacle depth read-only.
                blocks[1] = new RenderStateBlock(RenderStateMask.Blend | RenderStateMask.Depth)
                {
                    blendState = blend,
                    depthState = new DepthState(false, CompareFunction.LessEqual)
                };
                var list = new RendererListParams(renderingData.cullResults, drawing, filtering)
                {
                    tagName = new ShaderTagId("CrescendoMeter"),
                    isPassTagName = false,
                    tagValues = tags,
                    stateBlocks = blocks
                };

                using var builder = graph.AddRasterRenderPass<RendererPassData>(name, out var pass);
                pass.Renderers = graph.CreateRendererList(list);
                builder.UseAllGlobalTextures(true);
                builder.UseRendererList(pass.Renderers);
                builder.SetRenderAttachment(ink, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.Renderers);
                });
            }

            private static RendererListHandle CreateDepthNormalRendererList(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalLightData lightData,
                int layerMask)
            {
                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                    DepthNormalShaderTags,
                    renderingData,
                    cameraData,
                    lightData,
                    cameraData.defaultOpaqueSortFlags
                );

                drawingSettings.perObjectData = PerObjectData.None;

                FilteringSettings filteringSettings = new(RenderQueueRange.opaque, layerMask);
                RendererListParams rendererListParams = new(renderingData.cullResults, drawingSettings, filteringSettings);

                return renderGraph.CreateRendererList(rendererListParams);
            }

            // ==================================================
            // compose render passes
            // ==================================================

            private static readonly int FireDepthId = Shader.PropertyToID("_CrescendoFireDepth");
            private static readonly int FireGridId = Shader.PropertyToID("_CrescendoFireGrid");

            private sealed class FirePassData
            {
                public RendererListHandle Renderers, Rims;
                public TextureHandle Depth;
                public Vector4 Grid;
            }

            private sealed class FireCompositeData
            {
                public TextureHandle Source, Destination;
                public Material Material;
            }

            private void RecordVolumetricFire(RenderGraph graph, UniversalRenderingData renderingData,
                UniversalCameraData cameraData, UniversalLightData lightData, TextureDesc descriptor,
                TextureHandle depth, TextureHandle destination, Material material)
            {
                descriptor.name = "PixelWorld_VolumetricFire";
                descriptor.format = GraphicsFormat.R16G16B16A16_SFloat;
                descriptor.clearColor = Color.clear;
                var fire = graph.CreateTexture(descriptor);

                using (var builder = graph.AddRasterRenderPass<FirePassData>("Pixel Art Volumetric Fire", out var pass))
                {
                    var drawing = RenderingUtils.CreateDrawingSettings(new ShaderTagId("CrescendoVolumetricFire"),
                        renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                    var filtering = new FilteringSettings(RenderQueueRange.transparent, _transparentWorldLayers.value);
                    pass.Renderers = graph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawing, filtering));
                    var rimDrawing = RenderingUtils.CreateDrawingSettings(new ShaderTagId("CrescendoFireRim"),
                        renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                    pass.Rims = graph.CreateRendererList(new RendererListParams(renderingData.cullResults, rimDrawing, filtering));
                    pass.Depth = depth;
                    pass.Grid = new Vector4(_resolution.x, _resolution.y, 1f / _resolution.x, 1f / _resolution.y);
                    builder.UseRendererList(pass.Renderers);
                    builder.UseRendererList(pass.Rims);
                    builder.UseTexture(depth, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderAttachment(fire, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (FirePassData data, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalTexture(FireDepthId, data.Depth);
                        context.cmd.SetGlobalVector(FireGridId, data.Grid);
                        context.cmd.DrawRendererList(data.Renderers);
                        context.cmd.DrawRendererList(data.Rims);
                    });
                }

                using (var builder = graph.AddRasterRenderPass<FireCompositeData>("Pixel Art Composite Volumetric Fire", out var pass))
                {
                    pass.Source = fire;
                    pass.Destination = destination;
                    pass.Material = material;
                    builder.UseTexture(fire, AccessFlags.Read);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (FireCompositeData data, RasterGraphContext context) =>
                    {
                        var flipY = context.GetTextureUVOrigin(data.Source) != context.GetTextureUVOrigin(data.Destination);
                        var scaleBias = flipY ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f);
                        Blitter.BlitTexture(context.cmd, data.Source, scaleBias, data.Material, 1);
                    });
                }
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
                UniversalLightData lightData = frameData.Get<UniversalLightData>();

                if (resourceData.isActiveTargetBackBuffer)
                {
                    Debug.LogError("PixelArtRendererFeature requires an intermediate colour texture");
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;

                // ==================================================  
                // low-res render targets
                // ==================================================  

                TextureDesc lowResColorDesc = renderGraph.GetTextureDesc(source);
                lowResColorDesc.name = "PixelWorld_LowResolutionColor";
                lowResColorDesc.sizeMode = TextureSizeMode.Explicit;
                lowResColorDesc.width = _resolution.x;
                lowResColorDesc.height = _resolution.y;
                lowResColorDesc.depthBufferBits = DepthBits.None;
                lowResColorDesc.msaaSamples = MSAASamples.None;
                lowResColorDesc.bindTextureMS = false;
                lowResColorDesc.useDynamicScale = false;
                lowResColorDesc.useDynamicScaleExplicit = false;
                lowResColorDesc.filterMode = FilterMode.Point;
                lowResColorDesc.clearBuffer = true;
                lowResColorDesc.clearColor = cameraData.camera.backgroundColor;
                TextureHandle lowResColor = renderGraph.CreateTexture(lowResColorDesc);

                TextureDesc lowResDepthDesc = renderGraph.GetTextureDesc(resourceData.activeDepthTexture);
                lowResDepthDesc.name = "PixelWorld_LowResolutionDepth";
                lowResDepthDesc.sizeMode = TextureSizeMode.Explicit;
                lowResDepthDesc.width = _resolution.x;
                lowResDepthDesc.height = _resolution.y;
                lowResDepthDesc.msaaSamples = MSAASamples.None;
                lowResDepthDesc.bindTextureMS = false;
                lowResDepthDesc.useDynamicScale = false;
                lowResDepthDesc.useDynamicScaleExplicit = false;
                lowResDepthDesc.filterMode = FilterMode.Point;
                lowResDepthDesc.clearBuffer = true;
                TextureHandle lowResDepth = renderGraph.CreateTexture(lowResDepthDesc);

                TextureDesc lowResNormalsDesc = lowResColorDesc;
                lowResNormalsDesc.name = "PixelWorld_LowResolutionNormals";
                lowResNormalsDesc.format = UnityEngine.Rendering.Universal.Internal.DepthNormalOnlyPass.GetGraphicsFormat();
                lowResNormalsDesc.clearBuffer = true;
                lowResNormalsDesc.clearColor = Color.black;
                TextureHandle lowResNormals = renderGraph.CreateTexture(lowResNormalsDesc);

                // ==================================================
                // low-res color+depth pass
                // ==================================================

                using (var builder = renderGraph.AddRasterRenderPass<WorldPassData>("Pixel Art Low-Resolution World", out var passData))
                {
                    int toonMask = _worldLayers.value & _toonLayers.value;     // world and toon
                    int regularMask = _worldLayers.value & ~_toonLayers.value; // world and NOT toon

                    passData.RegularRenderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData, regularMask);
                    passData.ToonRenderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData, toonMask, _toonOverrideShader);

                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.RegularRenderers);
                    builder.UseRendererList(passData.ToonRenderers);
                    builder.SetRenderAttachment(lowResColor, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(lowResDepth, AccessFlags.Write);

                    // perform the draws
                    builder.SetRenderFunc(static (WorldPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.RegularRenderers);
                        context.cmd.DrawRendererList(data.ToonRenderers);
                    });
                }

                // ==================================================
                // low-res depth+normal pass
                // ==================================================

                using (var builder = renderGraph.AddRasterRenderPass<DepthNormalPassData>("Pixel Art Low-Resolution Depth Normals", out var passData))
                {
                    passData.Renderers = CreateDepthNormalRendererList(renderGraph, renderingData, cameraData, lightData, _worldLayers.value);

                    builder.UseRendererList(passData.Renderers);
                    builder.SetRenderAttachment(lowResNormals, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(lowResDepth, AccessFlags.ReadWrite);

                    builder.SetRenderFunc(static (DepthNormalPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.Renderers);
                    });
                }

                // ================================================== 
                // edge detection pass
                // ================================================== 

                TextureHandle outlinedColor = lowResColor;

                if (_edgeDetectMat != null)
                {
                    TextureDesc edgeDesc = lowResColorDesc;
                    edgeDesc.name = "PixelWorld_EdgeDetection";
                    edgeDesc.clearBuffer = false;

                    outlinedColor = renderGraph.CreateTexture(edgeDesc);

                    using var builder = renderGraph.AddRasterRenderPass<EdgePassData>("Pixel Art Edge Detection", out var passData);

                    passData.Color = lowResColor;
                    passData.Depth = lowResDepth;
                    passData.Normals = lowResNormals;
                    passData.Material = _edgeDetectMat;
                    passData.Resolution = _resolution;

                    builder.UseTexture(lowResColor, AccessFlags.Read);
                    builder.UseTexture(lowResDepth, AccessFlags.Read);
                    builder.UseTexture(lowResNormals, AccessFlags.Read);
                    builder.SetRenderAttachment(outlinedColor, 0, AccessFlags.Write);

                    builder.SetRenderFunc(static (EdgePassData data, RasterGraphContext context) =>
                    {
                        EdgeProperties.Clear();
                        EdgeProperties.SetTexture(PixelArtColorTextureId, data.Color);
                        EdgeProperties.SetTexture(PixelArtDepthTextureId, data.Depth);
                        EdgeProperties.SetTexture(CameraNormalsTextureId, data.Normals);
                        EdgeProperties.SetVector(PixelArtResolutionId, new Vector4(data.Resolution.x, data.Resolution.y, 0f, 0f));

                        // draw fullscreen quad
                        context.cmd.DrawProcedural(Matrix4x4.identity, data.Material, 0, MeshTopology.Quads, 4, 1, EdgeProperties);
                    });
                }

                // ================================================== 
                // low-res transparent world effects
                // ==================================================

                if (_transparentWorldLayers.value != 0)
                {
                    using var builder = renderGraph.AddRasterRenderPass<RendererPassData>("Pixel Art Low-Resolution Transparencies", out var passData);
                    var drawingSettings = RenderingUtils.CreateDrawingSettings(
                        ForwardShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                    var filteringSettings = new FilteringSettings(RenderQueueRange.transparent, _transparentWorldLayers.value);

                    // match urp's renderer-list state override; temp arrays stay alive until graph execution this frame.
                    var tagValues = new NativeArray<ShaderTagId>(1, Allocator.Temp);
                    tagValues[0] = ShaderTagId.none;
                    var stateBlocks = new NativeArray<RenderStateBlock>(1, Allocator.Temp);
                    stateBlocks[0] = new RenderStateBlock(RenderStateMask.Depth)
                    {
                        depthState = new DepthState(false, CompareFunction.LessEqual)
                    };
                    var rendererListParams = new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings)
                    {
                        tagValues = tagValues,
                        stateBlocks = stateBlocks,
                        isPassTagName = false
                    };
                    passData.Renderers = renderGraph.CreateRendererList(rendererListParams);

                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.Renderers);
                    // retain the outlined image for blending and test against opaque depth without changing it.
                    builder.SetRenderAttachment(outlinedColor, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(lowResDepth, AccessFlags.Read);
                    builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.Renderers);
                    });
                }

                // ==================================================
                // merge opted-in effect silhouettes, then outline them before upscale
                // ==================================================

                if (_transparentWorldLayers.value != 0 && _worldOutlineMat != null &&
                    _worldOutlineTuning != null && _worldOutlineTuning.outlineEnabled)
                {
                    var maskDesc = lowResColorDesc;
                    maskDesc.name = "PixelWorld_MergedOutlineMask";
                    maskDesc.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                    maskDesc.clearBuffer = true;
                    maskDesc.clearColor = Color.clear;
                    var mask = renderGraph.CreateTexture(maskDesc);

                    using (var builder = renderGraph.AddRasterRenderPass<RendererPassData>("Pixel Art Merged Effect Mask", out var passData))
                    {
                        var drawingSettings = RenderingUtils.CreateDrawingSettings(
                            OutlineMaskTag, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                        var filteringSettings = new FilteringSettings(RenderQueueRange.transparent, _transparentWorldLayers.value);
                        // only shaders with this explicit LightMode participate; other world effects stay unchanged.
                        var listParams = new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings);
                        passData.Renderers = renderGraph.CreateRendererList(listParams);
                        builder.UseRendererList(passData.Renderers);
                        builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                        builder.SetRenderAttachmentDepth(lowResDepth, AccessFlags.Read);
                        builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                        {
                            context.cmd.DrawRendererList(data.Renderers);
                        });
                    }

                    using (var builder = renderGraph.AddRasterRenderPass<OutlinePassData>("Pixel Art Merged Effect Outline", out var passData))
                    {
                        passData.Mask = mask;
                        passData.Material = _worldOutlineMat;
                        passData.Resolution = _resolution;
                        passData.Color = _worldOutlineTuning.color;
                        passData.Threshold = Mathf.Clamp(_worldOutlineTuning.threshold, 0.01f, 0.95f);
                        passData.Width = Mathf.Clamp(_worldOutlineTuning.width, 1, 4);
                        builder.UseTexture(mask, AccessFlags.Read);
                        builder.SetRenderAttachment(outlinedColor, 0, AccessFlags.ReadWrite);
                        // Keep world depth attached so the outline pass preserves combat VFX
                        builder.SetRenderAttachmentDepth(lowResDepth, AccessFlags.Read);
                        builder.SetRenderFunc(static (OutlinePassData data, RasterGraphContext context) =>
                        {
                            OutlineProperties.Clear();
                            OutlineProperties.SetTexture(OutlineMaskId, data.Mask);
                            OutlineProperties.SetVector(OutlineTexelSizeId,
                                new Vector4(1f / data.Resolution.x, 1f / data.Resolution.y, data.Resolution.x, data.Resolution.y));
                            OutlineProperties.SetColor(OutlineColorId, data.Color);
                            OutlineProperties.SetFloat(OutlineThresholdId, data.Threshold);
                            OutlineProperties.SetInt(OutlineWidthId, data.Width);
                            context.cmd.DrawProcedural(Matrix4x4.identity, data.Material, 0, MeshTopology.Triangles, 3, 1, OutlineProperties);
                        });
                    }
                }

                // ==================================================
                // upscale low-res depth to use for sprite occlusion
                // ================================================== 

                // weapon depth omits floors entirely; characters and effects retain the ordinary world depth.
                var obstacleDepth = lowResDepth;
                if ((_spriteLayers.value & _weaponLayers.value) != 0 && _floorLayers.value != 0)
                {
                    var obstacleDesc = lowResDepthDesc;
                    obstacleDesc.name = "PixelWorld_ObstacleDepth";
                    obstacleDepth = renderGraph.CreateTexture(obstacleDesc);
                    using var builder = renderGraph.AddRasterRenderPass<WorldPassData>("Pixel Art Weapon Obstacle Depth", out var passData);
                    var obstacleMask = _worldLayers.value & ~_floorLayers.value;
                    passData.RegularRenderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData,
                        obstacleMask & ~_toonLayers.value);
                    passData.ToonRenderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData,
                        obstacleMask & _toonLayers.value, _toonOverrideShader);
                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.RegularRenderers);
                    builder.UseRendererList(passData.ToonRenderers);
                    builder.SetRenderAttachmentDepth(obstacleDepth, AccessFlags.Write);
                    builder.SetRenderFunc(static (WorldPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.RegularRenderers);
                        context.cmd.DrawRendererList(data.ToonRenderers);
                    });
                }

                TextureDesc fullResDepthDesc = renderGraph.GetTextureDesc(resourceData.activeDepthTexture);
                fullResDepthDesc.name = "PixelWorld_WeaponDepth";
                fullResDepthDesc.msaaSamples = MSAASamples.None;
                fullResDepthDesc.bindTextureMS = false;
                fullResDepthDesc.filterMode = FilterMode.Point;
                fullResDepthDesc.clearBuffer = false;
                TextureHandle fullResDepth = renderGraph.CreateTexture(fullResDepthDesc);

                UpscaleDepth(renderGraph, obstacleDepth, fullResDepth, "Pixel Art Depth Upscale");

                // character depth still contains floors, and receives character writes independently of weapon depth.
                fullResDepthDesc.name = "PixelWorld_CharacterDepth";
                TextureHandle characterDepth = renderGraph.CreateTexture(fullResDepthDesc);
                UpscaleDepth(renderGraph, lowResDepth, characterDepth, "Pixel Art Character Depth Upscale");

                // ================================================== 
                // upscale and full-res sprite pass
                // ================================================== 

                TextureDesc fullResDesc = renderGraph.GetTextureDesc(source);
                fullResDesc.name = "PixelWorld_FullResolution";
                fullResDesc.depthBufferBits = DepthBits.None;
                fullResDesc.msaaSamples = MSAASamples.None;
                fullResDesc.bindTextureMS = false;
                fullResDesc.filterMode = FilterMode.Point;
                fullResDesc.clearBuffer = false;

                TextureHandle fullRes = renderGraph.CreateTexture(fullResDesc);

                renderGraph.AddBlitPass(
                    outlinedColor,
                    fullRes,
                    Vector2.one,
                    Vector2.zero,
                    filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest,
                    passName: "Pixel Art Upscale"
                );

                var volumeComposite = VolumetricFireVolume.CompositeMaterial;
                if (!volumeComposite) volumeComposite = BossDiscordanceAura.VolumeCompositeMaterial;
                var restingWeaponMask = _spriteLayers.value & _weaponLayers.value;
                var characterMask = _spriteLayers.value & ~_weaponLayers.value;
                var restingQueue = new RenderQueueRange(0, 2499);
                var frontQueue = new RenderQueueRange(2500, 2500);
                var meterInk = TextureHandle.nullHandle;
                if (CaptureCombatMeters && restingWeaponMask != 0)
                {
                    var inkDesc = fullResDesc;
                    inkDesc.name = "Character Combat Meter Ink";
                    inkDesc.format = QualitySettings.activeColorSpace == ColorSpace.Linear
                        ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
                    inkDesc.msaaSamples = MSAASamples.None;
                    inkDesc.bindTextureMS = false;
                    inkDesc.clearBuffer = true;
                    inkDesc.clearColor = Color.clear;
                    meterInk = renderGraph.CreateTexture(inkDesc);
                    frameData.GetOrCreate<CombatMeterFrame>().Ink = meterInk;
                }

                // resting weapons use obstacle depth, then characters cover them as before.
                if (restingWeaponMask != 0)
                {
                    using var builder = renderGraph.AddRasterRenderPass<RendererPassData>("Pixel Art Resting Weapons", out var passData);
                    passData.Renderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData,
                        restingWeaponMask, queueRange: restingQueue);
                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.Renderers);
                    builder.SetRenderAttachment(fullRes, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(fullResDepth, AccessFlags.Read);
                    builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.Renderers);
                    });
                }

                using (var builder = renderGraph.AddRasterRenderPass<RendererPassData>("Pixel Art Full-Resolution Sprites", out var passData))
                {
                    // queue 2500 explicitly opts full-resolution sprites into the front-weapon pass below.
                    passData.Renderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData, _spriteLayers.value & ~_weaponLayers.value,
                        queueRange: new RenderQueueRange(0, 2499));

                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.Renderers);
                    builder.SetRenderAttachment(fullRes, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(characterDepth, AccessFlags.ReadWrite);

                    builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.Renderers);
                    });
                }

                // ==================================================
                // front weapons: cover characters, retain obstacle occlusion
                // ==================================================

                using (var builder = renderGraph.AddRasterRenderPass<RendererPassData>("Pixel Art Front Weapons", out var passData))
                {
                    passData.Renderers = CreateRendererList(renderGraph, renderingData, cameraData, lightData, _spriteLayers.value,
                        queueRange: frontQueue);

                    // opted-in materials use ordinary depth testing with depth writes disabled.
                    builder.UseAllGlobalTextures(true);
                    builder.UseRendererList(passData.Renderers);
                    builder.SetRenderAttachment(fullRes, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(fullResDepth, AccessFlags.Read);
                    builder.SetRenderFunc(static (RendererPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(data.Renderers);
                    });
                }

                if (meterInk.IsValid())
                {
                    RecordMeterCoverage(renderGraph, renderingData, cameraData, lightData, "Capture Combat Meter Ink",
                        meterInk, fullResDepth, restingWeaponMask, restingQueue, includesMeters: true);
                    RecordMeterCoverage(renderGraph, renderingData, cameraData, lightData, "Combat Meter Character Coverage",
                        meterInk, characterDepth, characterMask, restingQueue, includesMeters: false);
                    RecordMeterCoverage(renderGraph, renderingData, cameraData, lightData, "Combat Meter Front Weapon Coverage",
                        meterInk, fullResDepth, _spriteLayers.value, frontQueue, includesMeters: false);
                }

                if (volumeComposite)
                    RecordVolumetricFire(renderGraph, renderingData, cameraData, lightData, lowResColorDesc, characterDepth, fullRes, volumeComposite);

                FireLightField.RecordPreview(renderGraph, frameData, fullRes);

                // all subsequent URP passes will use these
                resourceData.cameraColor = fullRes;
                resourceData.cameraDepth = characterDepth;
            }
        }
    }
}
