using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Telegraph Appearance")]
    public sealed class BossTelegraphAppearance : ScriptableObject
    {
        [SerializeField] private Material material;
        [SerializeField] private Vector2 brightness = new(1.7f, 3.4f);
        [SerializeField, Min(0f)] private float pulseFrequency = 3.6f;
        [SerializeField, Range(0f, 1f)] private float opacity = .90f;
        [SerializeField, Min(0f)] private float greenRatio = .035f;
        [SerializeField, Min(0f)] private float blueRatio = .055f;

        internal Material Material => material;
        internal float PeakRed => Mathf.Max(brightness.x, brightness.y);

        internal Vector4 Pulse(float elapsed, float amplitudeScale = 1f)
        {
            var pulse = .5f - .5f * amplitudeScale * Mathf.Cos(elapsed * pulseFrequency * 2f * Mathf.PI);
            return ColorAt(Mathf.Lerp(Mathf.Max(0f, brightness.x), PeakRed, pulse));
        }

        internal Vector4 ColorAt(float red) => new(red, red * greenRatio, red * blueRatio, opacity);
    }
}
