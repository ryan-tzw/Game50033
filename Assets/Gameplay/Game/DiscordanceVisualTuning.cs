using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Discordance Visuals")]
    public sealed class DiscordanceVisualTuning : ScriptableObject
    {
        [Header("Ink")]
        public Color darkInk = new Color(.18f, .08f, .25f);
        public Color violetInk = new Color(.49f, .275f, .682f);
        public Color brightInk = new Color(.75f, .43f, .89f);
        public Color lilacInk = new Color(.89f, .70f, .96f);
        public Color sweepInk = new Color(.953f, .894f, .812f);
        [Min(0f)] public float stageOneIntensity = .45f;
        [Min(0f)] public float stageTwoIntensity = .95f;
        [Min(0f)] public float overchargedIntensity = 1.42f;
        [Min(0f)] public float motionSpeed = 1f;

        [Header("Meter")]
        [Min(0f)] public float meterSpray = 1f;
        [Min(0f)] public float meterOverprintOffset = 1.45f;
        [Min(0f)] public float stageTwoShake = .65f;
        [Min(0f)] public float overchargedShake = 1.7f;
        public bool showResonanceStream;
        [Min(0f)] public float streamOpacity = .65f;

        [Header("Boss Aura")]
        public Material auraMaterial;
        [Min(0f)] public float shardDensity = 1f;
        [Min(0f)] public float shardReach = 1f;
        [Min(0f)] public float shardSize = 1f;
        [Min(.05f)] public float shardLifetime = .5f;
        public Color shardViolet = new Color(.32f, .16f, .48f);
        public Color shardPlum = new Color(.12f, .10f, .16f);
        [Min(.01f)] public float strokeRadius = 1f;
        [Min(.001f)] public float strokeWidth = 1f;
        [Min(.01f)] public float strokeRate = 1f;
        [Min(0f)] public float overprintOffset = 1f;
        [Tooltip("Nominal opacity in stages I, II and III. The second impression is slightly more translucent.")]
        public Vector3 overprintOpacity = new Vector3(.40f, .50f, .60f);

        [Header("Feedback")]
        [Min(.01f)] public float thresholdPulseDuration = .55f;
        [Min(0f)] public float thresholdPulseStrength = 1f;
        [Min(.01f)] public float bossImpactDuration = 1.02f;
        [Min(0f)] public float bossImpactReach = 1f;
        [Min(0f)] public float bossImpactWidth = 1f;
        [Min(.01f)] public float resonanceDuration = .8f;
        [Range(0f, 1f)] public float resonanceSuppression = .88f;

        internal float Intensity(int level) => level switch
        {
            1 => stageOneIntensity,
            2 => stageTwoIntensity,
            >= 3 => overchargedIntensity,
            _ => 0f
        };

        internal void ShardColors(int index, out Color fill, out Color backing)
        {
            var dark = index % 5 < 2;
            fill = dark ? shardViolet : index % 3 == 0 ? lilacInk : brightInk;
            backing = dark ? brightInk : shardPlum;
        }
    }
}
