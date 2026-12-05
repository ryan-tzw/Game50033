namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    [CreateAssetMenu(menuName = "Crescendo/Players/Locate Player")]
    public sealed class PlayerLocateTuning : ScriptableObject
    {
        [Header("Timing")]
        [Min(0.01f)] public float duration = 1.2f;
        [Tooltip("Cooldown starts when you use Locate Player")]
        [Min(0f)] public float cooldown = 1.5f;
        [Header("Beam")]
        [Range(0f, 1f)] public float opacity = 0.4f;
        [Header("Second keyboard player")]
        public Key keyboardPlayer2Key = Key.Semicolon;

        [HideInInspector] public Font numberFont;
        [HideInInspector] public Material beamMaterial;
        [HideInInspector] public Mesh coneMesh;
        [HideInInspector] public PixelArtRendererFeature pixelRenderer;
    }
}
