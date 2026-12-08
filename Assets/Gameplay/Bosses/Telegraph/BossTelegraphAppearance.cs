using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Telegraph Appearance")]
    public sealed class BossTelegraphAppearance : ScriptableObject
    {
        [SerializeField] private Material material;
        [SerializeField] private Material rotatingArrowMaterial;
        [SerializeField] private Vector2 brightness = new(1.7f, 3.4f);
        [SerializeField, Min(0f)] private float pulseFrequency = 3.6f;
        [SerializeField, Range(0f, 1f)] private float opacity = .90f;
        [SerializeField, Min(0f)] private float greenRatio = .035f;
        [SerializeField, Min(0f)] private float blueRatio = .055f;

        [Header("Circle and Lane")]
        [SerializeField, Min(.001f)] private float footprintBorderWidth = .12f;
        [SerializeField, Min(.001f)] private float footprintEdgeSoftness = .05f;
        [SerializeField, Range(0f, 1f)] private float footprintBorderOpacity = .78f;

        [Header("Cone")]
        [SerializeField, Range(0f, 1f)] private float coneInteriorOpacity = .14f;
        [SerializeField, Range(0f, 1f)] private float coneSideOpacity = .68f;
        [SerializeField, Range(0f, 1f)] private float coneArcOpacity = .88f;
        [SerializeField, Min(0f)] private float coneInteriorBrightness = .65f;
        [SerializeField, Min(0f)] private float coneSideBrightness = 1.45f;
        [SerializeField, Min(0f)] private float coneArcBrightness = 1.9f;
        [SerializeField, Min(0f)] private float coneSideWidth = .08f;
        [SerializeField, Min(1f)] private float coneArcWidthMultiplier = 1.4f;
        [SerializeField, Min(.001f)] private float coneEdgeSoftness = .018f;
        [SerializeField, Range(0f, 1f)] private float coneInteriorPulse = .04f;
        [SerializeField, Range(0f, 1f)] private float coneBorderPulse = .14f;

        [Header("Cone Radial Fill")]
        [SerializeField, Range(0f, 1f)] private float coneFilledOpacity = .22f;
        [SerializeField, Range(0f, 1f)] private float coneLeadingArcOpacity = .78f;
        [SerializeField, Min(0f)] private float coneLeadingArcBrightness = 2.2f;
        [SerializeField, Min(0f)] private float coneLeadingArcWidth = .075f;

        internal Material Material => material;
        internal Material RotatingArrowMaterial => rotatingArrowMaterial;
        internal float PeakRed => Mathf.Max(brightness.x, brightness.y);
        internal Vector4 FootprintInk(float fillOpacity) => new(footprintBorderWidth, footprintEdgeSoftness,
            footprintBorderOpacity, fillOpacity);
        internal Vector4 ConeOpacity(float elapsed) => new(coneInteriorOpacity, coneSideOpacity,
            coneArcOpacity, PulseAmount(elapsed, 1f));
        internal Vector4 ConeBrightness => new(coneInteriorBrightness, coneSideBrightness,
            coneArcBrightness, coneBorderPulse);
        internal Vector4 ConeStroke => new(coneSideWidth, coneArcWidthMultiplier, coneEdgeSoftness,
            coneInteriorPulse);
        internal Vector4 ConeReveal(float opacityScale) => new(Mathf.Lerp(coneInteriorOpacity, coneFilledOpacity, opacityScale),
            coneLeadingArcOpacity * opacityScale, coneLeadingArcBrightness, coneLeadingArcWidth);

        internal Vector4 Pulse(float elapsed, float amplitudeScale = 1f)
        {
            return ColorAt(Mathf.Lerp(Mathf.Max(0f, brightness.x), PeakRed, PulseAmount(elapsed, amplitudeScale)));
        }

        private float PulseAmount(float elapsed, float amplitudeScale) =>
            .5f - .5f * amplitudeScale * Mathf.Cos(elapsed * pulseFrequency * 2f * Mathf.PI);

        internal Vector4 ColorAt(float red) => new(red, red * greenRatio, red * blueRatio, opacity);
    }
}
