namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Crescendo/Rendering/Volumetric Fire")]
    public sealed class VolumetricFireTuning : ScriptableObject
    {
        [Min(.1f)] public float height = 2.25f;
        [Min(0f)] public float turbulence = 1.05f;
        [Min(0f)] public float speed = 1f;
        [Min(0f)] public float density = 1.8f;
        [Min(0f)] public float emission = 1f;
        [Range(8, 128)] public int raySamples = 64;
        [Min(0f)] public float ignitionSeconds = .58f;
        [Min(0f)] public float extinguishSeconds = 2.5f;
        [Min(0f)] public float boundsPadding = .45f;
        [ColorUsage(false, true)] public Color cool = new(.48f, .025f, .002f);
        [ColorUsage(false, true)] public Color warm = new(1.7f, .19f, .015f);
        [ColorUsage(false, true)] public Color hot = new(2.6f, 1.08f, .045f);
        [ColorUsage(false, true)] public Color core = new(3.1f, 2.5f, 1.12f);

        [Header("Soft Cel Shading")]
        [Range(2, 10)] public int colorBands = 4;
        [Range(0f, 1f)] public float silhouetteSharpness = .65f;
        [Min(.01f)] public float noiseScale = 2.52f;
        [Range(0f, 1f)] public float paletteWarmth = .25f;
    }
}
