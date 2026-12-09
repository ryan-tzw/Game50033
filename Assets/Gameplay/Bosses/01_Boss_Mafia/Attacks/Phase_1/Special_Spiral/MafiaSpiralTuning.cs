using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Mafia Bullet Spiral")]
    public sealed class MafiaSpiralTuning : ScriptableObject
    {
        [Header("Barrage")]
        [Range(1, 12)] public int streams = 5;
        [Min(0f)] public float rotationSpeed = 65f;
        [Min(.01f)] public float shotInterval = .035f;
        [Min(.1f)] public float projectileSpeed = 8f;
        [Min(.05f)] public float projectileLength = .30f;
        [Min(.01f)] public float projectileWidth = .12f;
        [Min(.05f)] public float projectileLifetime = 3f;
        [Min(0f)] public float projectileHeight = .25f;

        [Header("Warning")]
        public BossTelegraphAppearance warningAppearance;
        public Material tracerMaterial;
        [Min(0f)] public float rotatingWindup = .35f;
        [Min(.01f)] public float laneWidth = .22f;
        [Range(2, 4)] public int tracersPerLane = 3;
        [Min(.01f)] public float tracerLength = .65f;
        [Min(.01f)] public float tracerSpeed = 8f;

        [Header("Bullet Art")]
        public Sprite bullet;
        public Sprite[] impactFrames;
        [Min(.01f)] public float impactDuration = .10f;
        [Min(.01f)] public float impactSize = .32f;
    }
}
