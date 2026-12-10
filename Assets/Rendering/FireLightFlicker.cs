namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class FireLightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float intensityVariation = 0.20f;
        [SerializeField] private Color warmOrange = new(1f, 0.66f, 0.40f);
        [SerializeField] private Color warmYellow = new(1f, 0.78f, 0.53f);

        [SerializeField, Min(0f)] private float slowNoiseSpeed = 1.25f;
        [SerializeField, Min(0f)] private float fastNoiseSpeed = 7f;
        [SerializeField, Range(0f, 1f)] private float fastNoiseWeight = 0.18f;
        [SerializeField] private int seed = 17;

        private Light _light;
        private float _baseIntensity;
        private Color _baseColor;

        private void OnEnable()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _baseColor = _light.color;
        }

        private void Update()
        {
            float slowTime = Time.time * slowNoiseSpeed;
            float fastTime = Time.time * fastNoiseSpeed;
            float offset = (seed & 0xffff) * 0.37f;

            _light.intensity = _baseIntensity * (1f + intensityVariation * Sample(slowTime, fastTime, offset));
            _light.color = Color.Lerp(warmOrange, warmYellow, 0.5f + 0.5f * Sample(slowTime, fastTime, offset + 59f));
        }

        private void OnDisable()
        {
            if (!_light) return;
            _light.intensity = _baseIntensity;
            _light.color = _baseColor;
        }

        private float Sample(float slowTime, float fastTime, float offset)
        {
            float slow = Mathf.PerlinNoise(slowTime, offset + 0.53f);
            float fast = Mathf.PerlinNoise(fastTime, offset + 11.71f);
            return 2f * Mathf.Clamp01(Mathf.Lerp(slow, fast, fastNoiseWeight)) - 1f;
        }
    }
}
