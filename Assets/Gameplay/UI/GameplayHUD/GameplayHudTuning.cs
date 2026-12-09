namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Serialization;
    using UnityEngine.UIElements;

    [CreateAssetMenu(menuName = "Crescendo/UI/Gameplay HUD")]
    public sealed class GameplayHudTuning : ScriptableObject
    {
        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning bossDecorations;
        internal CrescendoUiPlaygroundTuning BossDecorations => bossDecorations;

        internal CrescendoUiTheme Theme => theme;
        internal Color Ink => theme != null ? theme.BasePlum : Color.black;
        internal Color Foreground => theme != null ? theme.Cream : Color.white;

        [SerializeField] private Shader characterCombatMeterShader;
        internal Shader CharacterCombatMeterShader => characterCombatMeterShader;

        [Header("Character Combat HUD (1920 x 1080 reference)")]
        [Min(0.1f)] public float attachedScale = 1f;
        [Min(12f)] public float attachedIconSize = 26f;
        [Min(0f)] public float attachedIconGap = 4f;
        public Vector2 attachedAbilityOffset = new(0f, 21f);
        [Min(3f)] public float attachedDodgeWidth = 11f;
        [Min(4f)] public float attachedDodgeHeight = 20f;
        [Min(0f)] public float attachedDodgeGap = 4f;
        [Min(3f)] public float attachedResourceWidth = 12f;
        [Tooltip("Zero matches the height of the dodge stack.")]
        [Min(0f)] public float attachedResourceHeight;
        [Min(0f)] public float attachedDodgeRowGap = 4f;
        [Min(0f)] public float attachedResourceRowGap = 4f;
        [Min(0f)] public float attachedDodgeOffset = 30f;
        [Min(0f)] public float attachedResourceOffset = 48f;
        public float attachedMeterBottom = 7f;
        [Min(0f)] public float attachedMeterSlant = 3f;
        [Min(0f)] public float attachedMeterRadius = 2.5f;
        [Min(0f)] public float attachedMeterOutline = 1.5f;
        [Min(0f)] public float attachedFollowHalfLife = 0.012f;
        [Min(0f)] public float attachedFacingHalfLife = 0.015f;
        public RechargeFlash dodgeSilhouetteFlash = new(0.25f, 0.82f);
        public RechargeFlash dodgeMeterFlash = new(0.22f, 0.85f);
        public RechargeFlash abilityIconFlash = new(0.22f, 0.95f);
        [Tooltip("Meter flash when Trombone reaches full Pressure.")]
        public RechargeFlash fullPressureFlash = new(0.22f, 0.35f);

        [System.Serializable]
        public sealed class RechargeFlash
        {
            [Min(0f)] public float duration;
            [Range(0f, 1f)] public float intensity;
            public AnimationCurve decay = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

            public RechargeFlash(float duration, float intensity)
            {
                this.duration = duration;
                this.intensity = intensity;
            }

            internal float Evaluate(float elapsed) => elapsed >= 0f && elapsed < duration
                ? intensity * Mathf.Clamp01(decay.Evaluate(elapsed / duration)) : 0f;
        }

        [Header("Boss meters (1920 x 1080 reference)")]
        [Min(20f)] public float bossHealthHeight = 26f;
        [Min(14f)] public float bossDiscordanceHeight = 26f;
        [Min(0f)] public float bossMeterInset = 2f;

        [Header("Boss Nameplate")]
        [Tooltip("Visual vertical offset of the lettering in UI pixels. Negative values move it up.")]
        public float bossNameVerticalOffset = -5f;
        public Vector2 bossNameplateOverprintOffset = new(2f, 3f);
        [Range(0f, 1f)] public float bossNameplateDitherOpacity = 0.63f;
        [Tooltip("Horizontal opacity fade away from the ends of the nameplate. Use 0 for no opacity falloff.")]
        [Min(0f)] public float bossNameplateDitherFalloff = 0.95f;

        [Header("Boss Buff Chips")]
        [Min(0f)] public float bossBuffChipSlant = 8f;
        [Range(0f, 3f)] public float bossBuffChipOutlineWidth = 2f;
        public Color bossBuffIconTint = new Color32(179, 124, 217, 255);

        [Header("Layout (1920 x 1080 reference)")]
        [Min(320f)] public float columnWidth = 440f;
        [Min(32f)] public float iconSize = 56f;
        [Min(24f)] public float dodgeIconSize = 40f;
        [Min(0f)] public float iconGap = 6f;
        [Min(0f)] public float panelPadding = 16f;
        [Min(0f)] public float playerGap = 16f;
        [Min(0f)] public float bottomMargin = 12f;
        [Min(24f)] public float instrumentSize = 50f;
        [Min(0f)] public float instrumentGap = 16f;
        public Color panelBackground = new(0.045f, 0.035f, 0.065f, 0.94f);
        [Min(0f)] public float panelBorderWidth = 1.4f;
        [Min(0f)] public float panelCornerRadius = 14f;
        [Header("Borders")]
        [Min(0f)] public float healthBorderWidth = 3f;
        [Min(0f)] public float promptBorderWidth = 1.5f;
        [Min(0f)] public float compactIconOutlineWidth = 2f;
        [Header("Health strip")]
        [Tooltip("Zero fits the health strip to the ability and dodge row.")]
        [Min(0f)] public float healthBarWidth;
        [Min(6f)] public float healthBarHeight = 16f;
        [Min(8f)] public float heartWidth = 18f;
        [Min(8f)] public float heartHeight = 20f;
        [Header("Heart shape")]
        [Min(0f)] public float heartOutlineWidth = 2.5f;
        public Color heartOutlineColor = new Color32(28, 23, 34, 255);
        [Min(0f)] public float heartNotchDepth = 3f;
        [Range(0.05f, 0.4f)] public float heartBottomTaper = 0.18f;
        [Header("Health animation")]
        [Min(0f)] public float healthMeterDuration = 0.4f;
        public AnimationCurve healthMeterEase = new(new Keyframe(0f, 0f, 3f, 3f), new Keyframe(1f, 1f, 0f, 0f));
        [Min(0f)] public float healthDamageFadeDuration = 0.4f;
        public AnimationCurve healthDamageFadeEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Min(0f)] public float healthShakeDuration = 0.2f;
        [Min(0f)] public float healthShakeAmplitude = 3f;
        [Min(0f)] public float healthShakeFrequency = 24f;
        public AnimationCurve healthShakeDecay = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Header("Downed status")]
        [Range(0f, 1f)] public float downedHudOpacity = 0.62f;
        public Font revivalCountdownFont;
        [Min(1f)] public float revivalCountdownSize = 64f;
        [Min(0f)] public float revivalFlashSeconds = 0.42f;
        [Range(0f, 1f)] public float revivalFlashOpacity = 0.55f;
        [Header("Typography")]
        public Font font;
        public Font headingFont;
        public float promptFontSize = 16f;
        [Tooltip("Used for input prompts and ability types. Also the fallback when Ability Number Font is unset.")]
        public Font promptFont;
        [Min(16f)] public float promptHeight = 24f;
        [Min(0f)] public float promptPadding = 4f;
        [Header("Ability numbers")]
        [FormerlySerializedAs("chargeFont")] public Font abilityNumberFont;
        [FormerlySerializedAs("chargeFontSize")]
        [Min(12f)] public float abilityNumberFontSize = 26f;
        public FontStyle abilityNumberFontStyle = FontStyle.Bold;
        [Tooltip("Optical offset for the centred countdown, in UI pixels. Positive X moves right; positive Y moves down.")]
        public Vector2 countdownOffset = new(0f, -3f);
        [Header("Charge counts")]
        [Min(0f)] public float chargeOutlineWidth = 1.25f;
        [Tooltip("X is the inset from the icon's right edge (positive moves left). Y is the offset from its top (positive moves down).")]
        public Vector2 chargeOffset = new(2f, -7f);
        [Header("Character selection")]
        [Min(0f)] public float previewIconInset = 12f;
        [Min(90f)] public float previewRowHeight = 124f;
        [Min(12f)] public float previewFontSize = 17f;
        [Min(24f)] public float portraitSize = 68f;
        [Range(1f, 1.25f)] public float portraitHighlightScale = 1.14f;
        [Min(0f)] public float portraitHighlightDuration = 0.22f;
        [Header("Ability Inspection")]
        public bool toggleAbilityInspection;
        [Range(0f, 1f)] public float inspectBackingScale = 0.42f;
        [Range(0f, 1f)] public float inspectDitherStrength = 0.38f;
        [Min(0f)] public float inspectGap = 12f;
        [Min(0f)] public float inspectPadding = 16f;
        [Min(12f)] public float inspectStatFontSize = 16f;
        public Color inspectBackground = new(0.04f, 0.055f, 0.085f, 0.98f);
        [Header("Appearance")]
        public Color emptyHeart = new(0.025f, 0.025f, 0.035f, 1f);
        public Color promptBackground = new(0.015f, 0.018f, 0.025f, 0.98f);
        [Range(0f, 1f)] public float cooldownOpacity = 0.78f;
        [Header("Ability artwork")]
        [Range(0f, 1f)] public float abilityGradientTopLeftStrength = 0.4f;
        [Range(0f, 1f)] public float abilityGradientBottomRightStrength = 0.035f;
        public Texture2D dodgeIcon;
        public Color dodgeTint = new(0.94f, 0.9f, 0.8f, 1f);
        public Texture2D sharedAbilityBorder;
        [Header("REV / RES badges")]
        [Min(10f)] public float interactionBadgeSize = 15f;
        [Min(0f)] public float interactionBadgePulseDuration = 0.38f;
        public Color revBadgeColor = new(0.34f, 0.96f, 0.88f);
        public Color resBadgeColor = new(1f, 0.76f, 0.33f);
        [Header("Input prompt artwork")]
        public VectorImage leftMouse;
        public VectorImage rightMouse;
        public VectorImage space;

        public int Revision { get; private set; }
        private void OnValidate() { Revision++; }
    }
}
