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
        [Tooltip("Before the intro, follow the first player along a long approach. Off keeps the camera on its scene viewpoint the whole time")]
        public bool followPlayersBeforeIntro;
    }

}
