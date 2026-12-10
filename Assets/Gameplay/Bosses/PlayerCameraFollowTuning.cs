using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(fileName = "PlayerCameraFollow", menuName = "Game50033/Tuning/Camera")]
    public class PlayerCameraFollowTuning : ScriptableObject
    {
        [Header("Camera")]
        public Vector3 cameraOffset = new Vector3(0f,10f,-10f);
        [Min(0f)] public float followSmoothing = 8f;
        [Min(0.1f)] public float panSmoothing = 2.5f;
        [Tooltip("After the intro the camera stays still. On: it settles halfway between player spawn and boss. Off: it settles on the viewpoint the camera has in the scene")]
        public bool holdCameraOnEncounter;
        [Tooltip("Follow the player group before the intro")]
        public bool followPlayersBeforeIntro;

        [Header("Combat Boss Bias")]
        public bool enableBossBias = true;
        [Range(0f, 1f)] public float bossInfluence = 0.08f;
        [Min(0f)] public float bossMaxOffset = 0.5f;
        [Min(0.01f)] public float bossBiasSmoothing = 2f;
    }

}
