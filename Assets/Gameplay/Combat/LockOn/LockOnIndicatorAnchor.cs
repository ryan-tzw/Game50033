namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class LockOnIndicatorAnchor : MonoBehaviour
    {
        [SerializeField, Tooltip("Optional override for the position at the target's feet.")]
        private Transform feet;
        [SerializeField, Min(0f), Tooltip("Ring radius in world units. Zero uses automatic sizing.")]
        private float worldRadius;

        internal Transform Feet => feet;
        internal float WorldRadius => worldRadius;
    }
}
