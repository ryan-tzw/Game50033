using UnityEngine;

namespace Game50033
{
    [DisallowMultipleComponent]
    public sealed class Boss3ArenaWallBuilder : MonoBehaviour
    {
#if UNITY_EDITOR

        [SerializeField] private GameObject sourceWall;
        [SerializeField, Min(0.1f)] private float radiusX = 12f;
        [SerializeField, Min(0.1f)] private float radiusZ = 8f;
        [SerializeField, Range(3, 128)] private int segmentCount = 16;
        [SerializeField, Tooltip("Angle of the first vertex around the ellipse, in degrees.")]
        private float rotationOffset;
        [SerializeField, Min(1f), Tooltip("Total depth multiplier. Adds width in the middle while keeping the inner and outer profiles intact.")]
        private float wallDepthScale = 1f;
        [SerializeField, Tooltip("Fits visual wall ends to their adjacent edges. Turn off to use Wall Overlap.")]
        private bool mitreCorners = true;
        [SerializeField, Min(0f), Tooltip("Extra visual length at each end when Mitre Corners is off.")]
        private float wallOverlap = 0.1f;
        [SerializeField, Min(0.01f), Tooltip("Height in world units above the floor for the closest wall. The cut can go through or below the stripe.")]
        private float minimumForegroundHeight = 0.82f;
        [SerializeField, Tooltip("Keeps full-height foreground walls and draws them with the transparent material.")]
        private bool foregroundFade;
        [SerializeField, Tooltip("Transparent toon material used while Foreground Fade is enabled.")]
        private Material foregroundFadeMaterial;
        [SerializeField] private Camera foregroundCamera;
        [SerializeField, Min(0.01f)] private float colliderHeight = 3f;

        [SerializeField, HideInInspector] private GameObject generatedRoot;
        [SerializeField, HideInInspector] private Mesh[] generatedMeshes;
#endif
    }
}
