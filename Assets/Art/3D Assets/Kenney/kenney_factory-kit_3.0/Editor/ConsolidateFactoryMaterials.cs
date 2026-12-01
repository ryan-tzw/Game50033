using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal static class ConsolidateFactoryMaterials
    {
        private const string KitPath = "Assets/Art/3D Assets/Kenney/kenney_factory-kit_3.0";
        private const string MaterialPath = KitPath + "/Factory_Colormap.mat";
        private const string PalettePath = KitPath + "/Textures/colormap.png";
        private const string SourceName = "colormap";

        [MenuItem("Tools/Materials/Consolidate Factory Materials")]
        internal static void Run()
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!palette || !shader)
            {
                Debug.LogError("Factory Kit: couldn't load the palette or URP/Lit shader.");
                return;
            }

            var shared = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), SourceName);
            var pending = new List<ModelImporter>();
            Material source = null;
            var alreadyMapped = 0;
            var skipped = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { KitPath })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
                {
                    Debug.LogWarning($"Factory Kit: no model importer for {path}.");
                    skipped++;
                    continue;
                }

                // the glass slot and any explicitly assigned alternate materials stay intact.
                if (importer.GetExternalObjectMap().TryGetValue(identifier, out var mapped))
                {
                    if (shared && mapped == shared)
                    {
                        alreadyMapped++;
                        continue;
                    }

                    Debug.LogWarning($"Factory Kit: keeping the existing colormap remap on {path}.");
                    skipped++;
                    continue;
                }

                var material = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()
                    .FirstOrDefault(material => material.name == SourceName);
                if (!material || material.shader != shader || material.mainTexture != palette ||
                    (source && material.ComputeCRC() != source.ComputeCRC()))
                {
                    Debug.LogWarning($"Factory Kit: no compatible palette material on {path}.");
                    skipped++;
                    continue;
                }

                source ??= material;
                pending.Add(importer);
            }

            if (!shared && source)
            {
                shared = new Material(source) { name = "Factory_Colormap", doubleSidedGI = true };
                shared.SetFloat("_Cull", (float)CullMode.Off);
                AssetDatabase.CreateAsset(shared, MaterialPath);
            }

            var remapped = 0;
            foreach (var importer in pending)
            {
                var path = importer.assetPath;
                try
                {
                    importer.AddRemap(identifier, shared);
                    importer.SaveAndReimport();
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (model && model.GetComponentsInChildren<Renderer>(true)
                        .Any(renderer => renderer.sharedMaterials.Contains(shared)))
                    {
                        remapped++;
                        continue;
                    }

                    importer.RemoveRemap(identifier);
                    importer.SaveAndReimport();
                    Debug.LogWarning($"Factory Kit: no renderer picked up the palette remap on {path}.");
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Factory Kit: couldn't remap {path}. {exception.Message}");
                }
                skipped++;
            }

            Debug.Log($"Factory Kit: {remapped} remapped, {alreadyMapped} already mapped, {skipped} skipped.");
        }
    }
}
