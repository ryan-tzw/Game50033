using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Mafia Fire")]
    public sealed class MafiaFireTuning : ScriptableObject
    {
        [Header("Presentation")]
        public VolumetricFireVolume volumePrefab;
        public Material boundaryMaterial;
        public BaseTelegraphEffect molotovWarning;
        public Sprite bottle;
        public Material bottleMaterial;
        public BossAttackAudioTuning poolAudio;
        [Min(.01f)] public float outlineWidth = .11f;
        [Range(0f, 1f)] public float activeFill = .11f;
        [Min(0f)] public float heightScale = .42f;
        [Min(0f)] public float densityScale = .48f;
        [Min(0f)] public float jetDensityScale = .12f;
        [Min(0f)] public float exteriorDensityScale = .085f;
        [Min(0f)] public float jetFadeSeconds = .25f;
        [Min(0f)] public float poolFadeSeconds = .65f;

        [Header("Molotov")]
        [Min(0f)] public float throwPoseLead = 1f / 6f;
        [Min(.05f)] public float flightSeconds = .62f;
        [Min(0f)] public float flightApex = 2.1f;
        [Min(.05f)] public float poolRadius = .75f;
        [Min(.01f)] public float poolSeconds = 3f;
        [Min(.01f)] public float burstSeconds = .18f;

        [Header("Flamethrower")]
        [Min(1)] public int arms = 4;
        [Min(.1f)] public float armLength = 15f;
        [Min(.05f)] public float startWidth = .5f;
        [Min(.05f)] public float endWidth = 5f;
        [Min(0f)] public float armBend = 1.5f;
        [Min(0f)] public float armWaves = 2f;
        public float rotationSpeed = 17.5f;
        [Min(.1f)] public float depositInterval = .8f;
        [Min(.05f)] public float depositRadius = .5f;
        [Min(.01f)] public float depositSeconds = 2f;

        [Header("Phase Two")]
        public Vector2 fallbackArenaHalfSize = new(8.4f, 7.1f);
        [Min(.1f)] public float safeRadius = 5.5f;
        [Min(0f)] public float warningSeconds = 3f;
        [Min(.01f)] public float spreadSeconds = 2f;
        [Min(0f)] public float damageGrace = .15f;
        [Min(.02f)] public float damageInterval = .65f;
        [Min(1)] public int damage = 1;
    }
}
