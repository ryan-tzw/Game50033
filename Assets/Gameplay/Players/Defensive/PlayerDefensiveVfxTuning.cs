namespace Game50033
{
    using UnityEngine;

    public sealed class PlayerDefensiveVfxTuning : ScriptableObject
    {
        public Material material;
        public Material stampMaterial;
        public Color contour = new(167f / 255f, 231f / 255f, 223f / 255f);
        public Color highlight = new(240f / 255f, 1f, 251f / 255f);
        public Color shieldFill = new(35f / 255f, 75f / 255f, 73f / 255f);

        [Header("Activation")]
        [Min(.001f)] public float fadeIn = .145f;
        [Min(.001f)] public float settle = .190f;
        [Min(1f)] public float startScale = 1.19f;
        [Min(.001f)] public float fadeOut = .170f;
        [Range(.01f, 1f)] public float fadeOutWindowFraction = .4f;
        [Range(0f, 1f)] public float initialOpacity = .66f;
        [Range(0f, 1f)] public float finalOpacity = .46f;
        [Min(.1f)] public float contourWidth = 1.15f;
        [Min(.1f)] public float contourGlowWidth = 3.2f;

        [Header("Successful contact")]
        [Min(.001f)] public float coreFade = .190f;
        [Min(.001f)] public float bloomDuration = .390f;
        [Min(1f)] public float bloomScale = 1.38f;
        [Min(.001f)] public float sharpExpansion = .300f;
        [Min(.001f)] public float sharpFade = .340f;
        [Min(1f)] public float sharpScale = 1.32f;
        [Min(.1f)] public float bloomWidth = 5.5f;
        [Range(0f, 1f)] public float bloomOpacity = .52f;
        [Range(0f, 1f)] public float sharpOpacity = .86f;

        [Header("Stamp timing from contact")]
        [Min(0f)] public float stampBegin = .030f;
        [Min(0f)] public float stampOvershootAt = .13075f;
        [Min(0f)] public float stampSettleAt = .185f;
        [Min(0f)] public float shieldDrawEnd = .145f;
        [Min(0f)] public float shieldFillStart = .120f;
        [Min(0f)] public float shieldFillEnd = .220f;
        [Min(0f)] public float checkDrawStart = .125f;
        [Min(0f)] public float checkDrawEnd = .210f;
        [Min(0f)] public float stampFadeStart = .265f;
        [Min(0f)] public float stampEnd = .500f;
        [Min(0f)] public float echoStart = .130f;
        [Min(0f)] public float echoEnd = .280f;

        [Header("Stamp appearance")]
        [Min(.01f)] public float stampSize = .28f;
        [Min(0f)] public float stampGap = .095f;
        [Min(0f)] public float stampRise = .18f;
        [Min(.01f)] public float stampStartScale = .27f;
        [Min(1f)] public float stampOvershootScale = 1.15f;
        [Min(1f)] public float echoScale = 1.72f;
        [Range(0f, 1f)] public float echoOpacity = .65f;
    }
}
