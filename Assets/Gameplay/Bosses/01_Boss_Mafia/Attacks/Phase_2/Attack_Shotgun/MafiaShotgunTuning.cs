using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Mafia Shotgun")]
    public sealed class MafiaShotgunTuning : ScriptableObject
    {
        [Header("Pellets")]
        public Material material;
        public Sprite pellet;
        [Range(1, 64)] public int pelletCount = 32;
        [Min(.01f)] public float blastTravel = .16f;
        [Range(0f, .25f)] public float speedVariation = .1f;
        [Min(.02f)] public float tracerLength = .42f;
        [Min(.01f)] public float tracerWidth = .09f;

        [Header("Discharge")]
        [Min(.01f)] public float flashDuration = .14f;
        [Min(.05f)] public float flashSize = .82f;
        [Min(0f)] public float muzzleDistance = .48f;
        [Min(0f)] public float muzzleHeight = .44f;
        [Range(0f, 1f)] public float blastOpacity = .32f;
        [Min(0f)] public float recoilDistance = .13f;
        [Min(.01f)] public float recoilDuration = .19f;

        [Header("Smoke")]
        [Range(0, 24)] public int smokePuffs = 13;
        public Vector2 smokeLifetime = new(.4f, .8f);
        [Range(0f, 1f)] public float smokeOpacity = .18f;
    }
}
