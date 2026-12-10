namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Experimental.Rendering;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.RenderGraphModule;
    using UnityEngine.Rendering.Universal;

    internal sealed class FireLightField : ScriptableRenderPass
    {
        private readonly FireOccluderHeight _heightfield;
        private ScriptableRenderContext _context;
        private Camera _camera;
        private int _worldLayers;

        private static readonly int HeightId = Shader.PropertyToID("_CrescendoFireOccluderHeights");
        private static readonly int EnvironmentId = Shader.PropertyToID("_CrescendoFireLightEnvironment");
        private static readonly int ShadowSettingsId = Shader.PropertyToID("_CrescendoFireShadowSettings");
        private static readonly int ShadowSamplingId = Shader.PropertyToID("_CrescendoFireShadowSampling");
        private static readonly int ShadowStyleId = Shader.PropertyToID("_CrescendoFireShadowStyle");
        private static readonly int SourcePreviewId = Shader.PropertyToID("_CrescendoFireSourcePreview");
        private static readonly GlobalKeyword ActorShadows = GlobalKeyword.Create("_CRESCENDO_FIRE_ACTOR_SHADOWS");
        private static readonly int TextureId = Shader.PropertyToID("_CrescendoFireLightField");
        private static readonly int BoundsId = Shader.PropertyToID("_CrescendoFireLightBounds");
        private static readonly int ReceiverId = Shader.PropertyToID("_CrescendoFireLightReceiver");
        private static readonly int EmitterId = Shader.PropertyToID("_CrescendoFireLightEmitter");
        private static readonly int NoiseId = Shader.PropertyToID("_CrescendoFireLightNoise");
        private static readonly int OrangeId = Shader.PropertyToID("_CrescendoFireLightOrange");
        private static readonly int YellowId = Shader.PropertyToID("_CrescendoFireLightYellow");

        private sealed class FieldFrame : ContextItem
        {
            internal TextureHandle field;
            public override void Reset() => field = TextureHandle.nullHandle;
        }

        private sealed class FieldPassData
        {
            internal readonly List<VolumetricFireVolume> emitters = new(8);
            internal Vector4 bounds, receivers, emission, noise, orange, yellow;
            internal Vector4 shadows, sampling, sourcePreview;
            internal TextureHandle heights;
            internal bool separateEnvironment;
            internal Vector4 shadowStyle;
            internal int instances;
        }

        private sealed class PreviewPassData
        {
            internal TextureHandle field, destination;
            internal Rect viewport, inset;
        }

        internal FireLightField(Material occluderMaterial) => _heightfield = new FireOccluderHeight(occluderMaterial);

        internal void SetWorldLayers(int layers) => _worldLayers = layers;

        internal void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            _camera = camera;
            _context = context;
            var cmd = CommandBufferPool.Get();
            cmd.SetGlobalVector(ReceiverId, Vector4.zero);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var camera = frameData.Get<UniversalCameraData>().camera;
            if (camera.cameraType is CameraType.Preview or CameraType.Reflection) return;

            var emitters = VolumetricFireVolume.ActiveVolumes;
            VolumetricFireVolume first = null;
            foreach (var volume in emitters)
            {
                if (volume.CanIlluminate(camera.cullingMask))
                {
                    first = volume;
                    break;
                }
            }
            if (!first) return;

            var tuning = first.LightField;
            var resolution = Mathf.Clamp(tuning.resolution, 64, 1024);
            var size = Vector2.Max(tuning.worldSize, Vector2.one);
            var min = tuning.worldCentre - size * .5f;
            var bounds = new Vector4(min.x, min.y, 1f / size.x, 1f / size.y);
            var floor = first.LightFieldFloor;
            var mode = tuning.shadows;
            var heights = TextureHandle.nullHandle;
            if (camera == _camera && (mode != FireLightFieldTuning.ShadowMode.Unshadowed ||
                tuning.shadowDebugView == FireLightFieldTuning.ShadowDebugView.Heightfield))
                heights = _heightfield.Record(graph, _context, camera, tuning, _worldLayers, bounds, floor);

            if (!heights.IsValid()) mode = FireLightFieldTuning.ShadowMode.Unshadowed;
            var actors = mode == FireLightFieldTuning.ShadowMode.EnvironmentAndActors;
            var textureDesc = new TextureDesc(resolution, resolution)
            {
                name = "Fire Light Field HDR",
                format = GraphicsFormat.R16G16B16A16_SFloat,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            };
            var texture = graph.CreateTexture(textureDesc);
            var environment = TextureHandle.nullHandle;
            if (actors)
            {
                textureDesc.name = "Fire Light Environment Only";
                environment = graph.CreateTexture(textureDesc);
            }

            RecordAccumulation(graph, camera, tuning, bounds, floor, mode, texture, environment, heights, previewSources: false);

            var preview = tuning.shadowDebugView switch
            {
                FireLightFieldTuning.ShadowDebugView.Heightfield => heights,
                FireLightFieldTuning.ShadowDebugView.Illumination => texture,
                _ => tuning.debugPreview ? texture : TextureHandle.nullHandle
            };
            if (tuning.shadowDebugView == FireLightFieldTuning.ShadowDebugView.EmissionSources)
            {
                textureDesc.name = "Fire Light Emission Sources";
                preview = graph.CreateTexture(textureDesc);
                RecordAccumulation(graph, camera, tuning, bounds, floor, mode, preview,
                    TextureHandle.nullHandle, TextureHandle.nullHandle, previewSources: true);
            }
            if (preview.IsValid()) frameData.GetOrCreate<FieldFrame>().field = preview;
        }

        private static void RecordAccumulation(RenderGraph graph, Camera camera, FireLightFieldTuning tuning,
            Vector4 bounds, float floor, FireLightFieldTuning.ShadowMode mode, TextureHandle output,
            TextureHandle environment, TextureHandle heights, bool previewSources)
        {
            using var builder = graph.AddRasterRenderPass<FieldPassData>(
                previewSources ? "Fire Light Emission Sources" : "Fire Light Field", out var pass);
            pass.emitters.Clear();
            foreach (var volume in VolumetricFireVolume.ActiveVolumes)
                if (volume.LightField == tuning && volume.CanIlluminate(camera.cullingMask))
                    pass.emitters.Add(volume);

            pass.bounds = bounds;
            pass.receivers = new Vector4(1f, floor, tuning.heightFalloff, tuning.overlapCompression);
            pass.emission = new Vector4(tuning.intensity, Mathf.Max(.05f, tuning.falloffDistance), tuning.trailIntensity, tuning.intensityVariation);
            pass.noise = new Vector4(Time.time * tuning.slowNoiseSpeed, Time.time * tuning.fastNoiseSpeed,
                tuning.fastNoiseWeight, tuning.localNoiseScale);
            pass.orange = tuning.warmOrange.linear;
            pass.yellow = tuning.warmYellow.linear;
            pass.heights = heights;
            pass.shadows = new Vector4((int)mode, Mathf.Clamp(tuning.shadowSteps, 4, 32), tuning.heightBias, tuning.softness);
            var sources = Mathf.Clamp(tuning.sourceSamples, 1, 3);
            pass.sampling = new Vector4(tuning.shadowStrength, tuning.receiverHeight, sources,
                Mathf.Clamp(tuning.heightfieldResolution, 64, 512));
            pass.shadowStyle = new Vector4(Mathf.Max(0f, tuning.sourceSpread), tuning.shadowEdgeContrast, 0f, 0f);
            pass.sourcePreview = new Vector4(tuning.debugReceiver.x, tuning.debugReceiver.y, previewSources ? 1f : 0f, 0f);
            pass.separateEnvironment = environment.IsValid();
            pass.instances = previewSources ? sources : 1;

            if (heights.IsValid()) builder.UseTexture(heights);
            builder.SetRenderAttachment(output, 0, AccessFlags.Write);
            if (pass.separateEnvironment)
            {
                builder.SetRenderAttachment(environment, 1, AccessFlags.Write);
                builder.SetGlobalTextureAfterPass(environment, EnvironmentId);
            }
            if (!previewSources) builder.SetGlobalTextureAfterPass(output, TextureId);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (FieldPassData data, RasterGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetGlobalVector(BoundsId, data.bounds);
                if (data.sourcePreview.z == 0f)
                {
                    cmd.SetGlobalVector(ReceiverId, data.receivers);
                    cmd.SetGlobalVector(ShadowSettingsId, data.shadows);
                }
                if (data.heights.IsValid()) cmd.SetGlobalTexture(HeightId, data.heights);
                cmd.SetGlobalVector(ShadowSamplingId, data.sampling);
                cmd.SetGlobalVector(SourcePreviewId, data.sourcePreview);
                cmd.SetGlobalVector(ShadowStyleId, data.shadowStyle);
                cmd.SetGlobalVector(EmitterId, data.emission);
                cmd.SetGlobalVector(NoiseId, data.noise);
                cmd.SetGlobalVector(OrangeId, data.orange);
                cmd.SetGlobalVector(YellowId, data.yellow);
                cmd.SetKeyword(ActorShadows, data.separateEnvironment);
                foreach (var emitter in data.emitters) emitter.DrawIllumination(cmd, data.instances);
                cmd.SetKeyword(ActorShadows, false);
                data.emitters.Clear();
            });
        }

        internal static void RecordPreview(RenderGraph graph, ContextContainer frameData, TextureHandle destination)
        {
            if (!frameData.Contains<FieldFrame>()) return;
            var texture = frameData.Get<FieldFrame>().field;
            if (!texture.IsValid()) return;

            var target = graph.GetTextureDesc(destination);
            var viewport = new Rect(0, 0, target.width, target.height);
            var side = Mathf.Min(viewport.width, viewport.height) * .29f;

            using var builder = graph.AddRasterRenderPass<PreviewPassData>("Preview Fire Light Field", out var pass);
            pass.field = texture;
            pass.destination = destination;
            pass.viewport = viewport;
            pass.inset = new Rect(viewport.width - side - 12f, viewport.height - side - 12f, side, side);
            builder.UseTexture(texture);
            builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PreviewPassData data, RasterGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetViewport(data.inset);
                var flip = context.GetTextureUVOrigin(data.field) != context.GetTextureUVOrigin(data.destination);
                Blitter.BlitTexture(cmd, data.field, flip ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f),
                    0f, true);
                cmd.SetViewport(data.viewport);
            });
        }
    }
}
