namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Experimental.Rendering;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.RenderGraphModule;

    internal sealed class FireOccluderHeight
    {
        private static readonly int BoundsId = Shader.PropertyToID("_CrescendoFireLightBounds");
        private static readonly int FloorId = Shader.PropertyToID("_CrescendoFireOccluderFloor");
        private static readonly int ShapeId = Shader.PropertyToID("_FireActorShape");
        private static readonly int AxisId = Shader.PropertyToID("_FireActorAxis");
        private static readonly ShaderTagId Forward = new("UniversalForward");
        private static readonly ShaderTagId ForwardOnly = new("UniversalForwardOnly");
        private static readonly ShaderTagId Unlit = new("SRPDefaultUnlit");

        private readonly Plane[] _planes = new Plane[6];
        private readonly Material _material;
        private readonly MaterialPropertyBlock _properties = new();

        private sealed class PassData
        {
            internal RendererListHandle environment;
            internal Material material;
            internal MaterialPropertyBlock properties;
            internal Vector4 bounds;
            internal float floor;
            internal readonly List<(Vector4 shape, Vector4 axis)> actors = new(8);
        }

        internal FireOccluderHeight(Material material) => _material = material;

        internal TextureHandle Record(RenderGraph graph, ScriptableRenderContext context, Camera camera,
            FireLightFieldTuning tuning, int worldLayers, Vector4 bounds, float floor)
        {
            if (!_material || !camera.TryGetCullingParameters(false, out var culling))
                return TextureHandle.nullHandle;

            // Use a separate top-down cull so off-screen walls between two field points can still block light.
            var size = new Vector2(1f / bounds.z, 1f / bounds.w);
            var centre = new Vector2(bounds.x, bounds.y) + size * .5f;
            var eye = new Vector3(centre.x, floor + 16f, centre.y);
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
                Matrix4x4.TRS(eye, Quaternion.LookRotation(Vector3.down, Vector3.forward), Vector3.one).inverse;
            var projection = Matrix4x4.Ortho(-size.x * .5f, size.x * .5f, -size.y * .5f, size.y * .5f, .01f, 32f);
            culling.cullingMatrix = projection * view;
            culling.origin = eye;
            culling.isOrthographic = true;
            culling.cullingOptions &= ~(CullingOptions.OcclusionCull | CullingOptions.NeedsLighting |
                CullingOptions.NeedsReflectionProbes | CullingOptions.ShadowCasters | CullingOptions.Stereo);
            culling.cullingPlaneCount = _planes.Length;
            GeometryUtility.CalculateFrustumPlanes(culling.cullingMatrix, _planes);
            for (var i = 0; i < _planes.Length; i++) culling.SetCullingPlane(i, _planes[i]);
            var mask = worldLayers & tuning.occluderLayers.value;
            culling.cullingMask = (uint)mask;
            var culled = context.Cull(ref culling);

            var drawing = new DrawingSettings(Forward, new SortingSettings(camera) { criteria = SortingCriteria.None })
            {
                overrideMaterial = _material,
                overrideMaterialPassIndex = 0
            };
            drawing.SetShaderPassName(1, ForwardOnly);
            drawing.SetShaderPassName(2, Unlit);
            var filtering = new FilteringSettings(RenderQueueRange.opaque, mask);

            var resolution = Mathf.Clamp(tuning.heightfieldResolution, 64, 512);
            var texture = graph.CreateTexture(new TextureDesc(resolution, resolution)
            {
                name = "Fire Occluder Heights",
                format = GraphicsFormat.R16G16B16A16_SFloat,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            });

            using var builder = graph.AddRasterRenderPass<PassData>("Fire Occluder Heights", out var pass);
            pass.environment = graph.CreateRendererList(new RendererListParams(culled, drawing, filtering));
            pass.material = _material;
            pass.properties = _properties;
            pass.bounds = bounds;
            pass.floor = floor;
            pass.actors.Clear();
            if (tuning.shadows == FireLightFieldTuning.ShadowMode.EnvironmentAndActors)
            {
                foreach (var actor in FireShadowActor.Active)
                    if (actor.TryGetProxy(camera.cullingMask, out var shape, out var axis))
                        pass.actors.Add((shape, axis));
            }

            builder.UseRendererList(pass.environment);
            builder.SetRenderAttachment(texture, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetGlobalVector(BoundsId, data.bounds);
                cmd.SetGlobalFloat(FloorId, data.floor);
                cmd.DrawRendererList(data.environment);
                foreach (var (shape, axis) in data.actors)
                {
                    data.properties.SetVector(ShapeId, shape);
                    data.properties.SetVector(AxisId, axis);
                    cmd.DrawProcedural(Matrix4x4.identity, data.material, 1, MeshTopology.Quads, 4, 1, data.properties);
                }
                data.actors.Clear();
            });
            return texture;
        }
    }
}
