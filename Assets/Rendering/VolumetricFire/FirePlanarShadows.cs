namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Experimental.Rendering;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.RenderGraphModule;
    using UnityEngine.Rendering.Universal;

    internal sealed class FirePlanarShadows
    {
        internal const int MaximumEmitters = 8;
        private static readonly ShaderTagId CasterTag = new("CrescendoFirePlanarCaster");
        private static readonly int BoundsId = Shader.PropertyToID("_CrescendoFireLightBounds");
        private static readonly int EmitterId = Shader.PropertyToID("_CrescendoFireLightEmitter");
        private static readonly int SettingsId = Shader.PropertyToID("_CrescendoFirePlanarSettings");

        internal readonly struct Atlas
        {
            internal readonly TextureHandle Texture;
            internal readonly int TileSize, TilesAcross;

            internal Atlas(TextureHandle texture, int tileSize, int tilesAcross)
            {
                Texture = texture;
                TileSize = tileSize;
                TilesAcross = tilesAcross;
            }

            internal Vector4 Tile(int index) => new(index % TilesAcross * TileSize, index / TilesAcross * TileSize,
                1f / (TileSize * TilesAcross), TileSize);
        }

        private sealed class PassData
        {
            internal readonly List<VolumetricFireVolume> emitters = new(MaximumEmitters);
            internal readonly List<FirePlanarWeaponCaster> extraWeapons = new(8);
            internal Atlas atlas;
            internal RendererListHandle casters;
            internal Vector4 bounds, settings, emission;
            internal bool uvStartsAtTop;
        }

        internal static Atlas Record(RenderGraph graph, ContextContainer frameData, List<VolumetricFireVolume> emitters,
            int casterLayers, FireLightFieldTuning tuning, Vector4 bounds, float floor, int resolution)
        {
            if (casterLayers == 0 || emitters.Count == 0 || tuning.shadowStrength <= 0f) return default;

            var across = Mathf.CeilToInt(Mathf.Sqrt(emitters.Count));
            var tileSize = Mathf.Min(SystemInfo.maxTextureSize / across, resolution);
            var size = tileSize * across;
            var format = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Blend)
                ? GraphicsFormat.R8_UNorm : GraphicsFormat.R8G8B8A8_UNorm;
            var texture = graph.CreateTexture(new TextureDesc(size, size)
            {
                name = "Fire Planar Shadow Masks",
                format = format,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            });

            var camera = frameData.Get<UniversalCameraData>().camera;
            var culling = frameData.Get<UniversalRenderingData>().cullResults;
            var drawing = new DrawingSettings(CasterTag, new SortingSettings(camera) { criteria = SortingCriteria.None });
            var filtering = new FilteringSettings(RenderQueueRange.all, casterLayers);

            using var builder = graph.AddRasterRenderPass<PassData>("Fire Planar Shadow Masks", out var pass);
            pass.emitters.Clear();
            pass.emitters.AddRange(emitters);
            pass.extraWeapons.Clear();
            foreach (var weapon in FirePlanarWeaponCaster.Active)
                if (weapon.Prepare(camera.cullingMask)) pass.extraWeapons.Add(weapon);

            pass.casters = graph.CreateRendererList(new RendererListParams(culling, drawing, filtering));
            pass.atlas = new Atlas(texture, tileSize, across);
            pass.bounds = bounds;
            pass.settings = new Vector4(floor, tuning.planarSourceHeight, tuning.planarMaxThrow, tuning.falloffDistance + 2f);
            pass.emission = new Vector4(tuning.intensity, Mathf.Max(.05f, tuning.falloffDistance), tuning.trailIntensity, tuning.intensityVariation);
            pass.uvStartsAtTop = SystemInfo.graphicsUVStartsAtTop;

            builder.UseRendererList(pass.casters);
            builder.SetRenderAttachment(texture, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetGlobalVector(BoundsId, data.bounds);
                cmd.SetGlobalVector(EmitterId, data.emission);
                cmd.SetGlobalVector(SettingsId, data.settings);
                var tileSize = data.atlas.TileSize;
                var atlasSize = tileSize * data.atlas.TilesAcross;
                for (var i = 0; i < data.emitters.Count; i++)
                {
                    var tile = data.atlas.Tile(i);
                    var y = data.uvStartsAtTop ? atlasSize - tileSize - tile.y : tile.y;
                    cmd.SetViewport(new Rect(tile.x, y, tileSize, tileSize));
                    data.emitters[i].BindPlanarFootprint(cmd);
                    cmd.DrawRendererList(data.casters);
                    foreach (var weapon in data.extraWeapons) weapon.Draw(cmd);
                }
                cmd.SetViewport(new Rect(0, 0, atlasSize, atlasSize));
                data.emitters.Clear();
                data.extraWeapons.Clear();
            });
            return pass.atlas;
        }
    }
}
