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
        }

        private sealed class PreviewPassData
        {
            internal TextureHandle field, destination;
            internal Rect viewport, inset;
        }

        internal static void ResetCamera(ScriptableRenderContext context)
        {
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
            var texture = graph.CreateTexture(new TextureDesc(resolution, resolution)
            {
                name = "Fire Light Field HDR",
                format = GraphicsFormat.R16G16B16A16_SFloat,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            });

            using var builder = graph.AddRasterRenderPass<FieldPassData>("Fire Light Field", out var pass);
            pass.emitters.Clear();
            foreach (var volume in emitters)
                if (volume.LightField == tuning && volume.CanIlluminate(camera.cullingMask))
                    pass.emitters.Add(volume);

            pass.bounds = new Vector4(min.x, min.y, 1f / size.x, 1f / size.y);
            pass.receivers = new Vector4(1f, first.LightFieldFloor, tuning.heightFalloff, tuning.overlapCompression);
            pass.emission = new Vector4(tuning.intensity, Mathf.Max(.05f, tuning.falloffDistance), tuning.trailIntensity, tuning.intensityVariation);
            pass.noise = new Vector4(Time.time * tuning.slowNoiseSpeed, Time.time * tuning.fastNoiseSpeed,
                tuning.fastNoiseWeight, tuning.localNoiseScale);
            pass.orange = tuning.warmOrange.linear;
            pass.yellow = tuning.warmYellow.linear;

            if (tuning.debugPreview) frameData.GetOrCreate<FieldFrame>().field = texture;
            builder.SetRenderAttachment(texture, 0, AccessFlags.Write);
            builder.SetGlobalTextureAfterPass(texture, TextureId);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (FieldPassData data, RasterGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetGlobalVector(BoundsId, data.bounds);
                cmd.SetGlobalVector(ReceiverId, data.receivers);
                cmd.SetGlobalVector(EmitterId, data.emission);
                cmd.SetGlobalVector(NoiseId, data.noise);
                cmd.SetGlobalVector(OrangeId, data.orange);
                cmd.SetGlobalVector(YellowId, data.yellow);
                foreach (var emitter in data.emitters) emitter.DrawIllumination(cmd);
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
