namespace Game50033
{
    using System;
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class MafiaLamppostLighting : MonoBehaviour
    {
        [SerializeField] private MafiaLamppostLightTuning tuning;
        [SerializeField] private Light[] lampposts = Array.Empty<Light>();

        private Lamp[] _lamps;

        private readonly struct Lamp
        {
            public readonly Light Light;
            public readonly float Intensity;
            public readonly float Range;
            public readonly float NoiseChannel;

            public Lamp(Light light, int index)
            {
                Light = light;
                Intensity = light.intensity;
                Range = light.range;
                NoiseChannel = 3.71f + index * 13.37f;
            }
        }

        private void OnEnable()
        {
            _lamps = new Lamp[lampposts.Length];
            for (int i = 0; i < lampposts.Length; i++)
            {
                if (lampposts[i]) _lamps[i] = new Lamp(lampposts[i], i);
            }
        }

        private void Update()
        {
            if (!tuning || !tuning.modulationEnabled)
            {
                RestoreBaselines();
                return;
            }

            float time = Time.time * tuning.noiseSpeed;
            foreach (var lamp in _lamps)
            {
                if (!lamp.Light) continue;
                lamp.Light.intensity = lamp.Intensity * (1f + tuning.intensityVariation * Sample(time, lamp.NoiseChannel));
                lamp.Light.range = lamp.Range * (1f + tuning.rangeVariation * Sample(time, lamp.NoiseChannel + 59f));
            }
        }

        private void OnDisable() => RestoreBaselines();

        private void RestoreBaselines()
        {
            foreach (var lamp in _lamps)
            {
                if (!lamp.Light) continue;
                if (lamp.Light.intensity != lamp.Intensity) lamp.Light.intensity = lamp.Intensity;
                if (lamp.Light.range != lamp.Range) lamp.Light.range = lamp.Range;
            }
        }

        private static float Sample(float time, float channel)
        {
            return 2f * Mathf.Clamp01(Mathf.PerlinNoise(time, channel)) - 1f;
        }
    }
}
