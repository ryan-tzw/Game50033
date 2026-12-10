namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class FireShadowActor : MonoBehaviour
    {
        internal static readonly List<FireShadowActor> Active = new(8);

        [SerializeField, Min(.1f)] private float widthScale = .8f;
        [SerializeField, Min(.05f)] private float depth = .28f;

        private SpriteRenderer _sprite;

        private void OnEnable()
        {
            _sprite = GetComponent<SpriteRenderer>();
            Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        internal bool TryGetProxy(int layerMask, out Vector4 shape, out Vector4 axis)
        {
            shape = axis = default;
            if (!_sprite.enabled || _sprite.forceRenderingOff || !_sprite.sprite || _sprite.color.a <= .01f ||
                _sprite.shadowCastingMode == ShadowCastingMode.Off || (layerMask & (1 << gameObject.layer)) == 0)
                return false;

            var bounds = _sprite.bounds;
            var right = transform.right;
            var across = new Vector2(right.x, right.z).normalized;
            if (across == Vector2.zero) across = Vector2.right;

            // Read the actual upright sprite transform, before the forward pass billboards it.
            shape = new Vector4(bounds.center.x, bounds.center.z, bounds.max.y, bounds.size.y);
            axis = new Vector4(across.x, across.y, _sprite.localBounds.extents.x * Mathf.Abs(transform.lossyScale.x) * widthScale, depth * .5f);
            return axis.z > 0f && shape.w > 0f;
        }
    }
}
