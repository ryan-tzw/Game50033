namespace Game50033
{
    using UnityEngine;

    // a floating number built from glyph sprites; rises, fades and removes itself. Spawned by HitEffect.
    // REV/RES numbers also get a treble clef and a staff that draws in behind them (see DamageNumberLook).
    public sealed class DamageNumber : MonoBehaviour
    {
        private SpriteRenderer[] _renderers;
        private SpriteRenderer _staff;
        private Sprite[] _staffSteps;
        private float _drawIn;
        private Vector3 _origin;
        private Color _color;
        private float _rise;
        private float _scale;
        private float _referenceCameraSize;
        private float _lifetime;
        private float _startedAt;

        public static void Spawn(Vector3 position, string text, HitEffectRequest.Type type, HitEffect.DamageNumberStyle style,
            DamageNumberLook look)
        {
            if (string.IsNullOrEmpty(text) || look == null || look.rendering.material == null) return;
            var glyphs = look.Glyphs(type);
            if (!glyphs.IsValid) return;

            var layer = LayerMask.NameToLayer(look.rendering.layer);
            if (layer < 0) layer = 0;
            var go = new GameObject($"Damage {text}") { layer = layer };
            go.transform.position = position;
            go.transform.localScale = Vector3.one * style.scale;
            var number = go.AddComponent<DamageNumber>();
            var units = look.UnitsPerPixel;
            var order = look.rendering.sortingOrder;

            // every part sits under one content child so the whole splat can be centred on the spawn point.
            var content = new GameObject("Content") { layer = layer }.transform;
            content.SetParent(go.transform, false);

            // lay glyphs out left to right in the number's own plane, starting at the number's left edge (x = 0).
            var renderers = new System.Collections.Generic.List<SpriteRenderer>(text.Length + 2);
            var spacing = look.glyphs.spacing * units;
            var x = 0f;
            var placed = 0;
            foreach (var character in text)
            {
                var index = look.glyphs.order.IndexOf(character);
                if (index < 0 || index >= glyphs.Sprites.Length) continue;
                if (placed++ > 0) x += spacing;
                var width = glyphs.Widths[index];
                var glyph = Part(content, character.ToString(), glyphs.Sprites[index], look, order + 2, layer);
                glyph.transform.localPosition = new Vector3(x + width * 0.5f, 0f, 0f);
                renderers.Add(glyph);
                x += width;
            }
            var numberWidth = x;
            var left = 0f;

            if (type == HitEffectRequest.Type.Resonance && look.resonance.show)
            {
                var clef = look.Clef();
                if (clef != null)
                {
                    var part = Part(content, "Clef", clef, look, order + 1, layer);
                    part.transform.localPosition = look.resonance.clefOffset * units;
                    renderers.Add(part);
                    left = Mathf.Min(left, part.transform.localPosition.x - clef.bounds.extents.x);
                }

                var steps = look.StaffSteps();
                if (steps != null)
                {
                    var staff = Part(content, "Staff", steps[0], look, order, layer);
                    staff.transform.localPosition = look.resonance.staffOffset * units;
                    renderers.Add(staff);
                    number._staff = staff;
                    number._staffSteps = steps;
                    number._drawIn = look.resonance.drawInDuration;
                }
            }

            // centre the clef-to-last-digit span on the spawn point; the staff's faded tail is not counted.
            content.localPosition = new Vector3(-(left + numberWidth) * 0.5f, 0f, 0f);

            number._renderers = renderers.ToArray();
            number._origin = position;
            number._color = style.color;
            number._rise = style.riseDistance;
            number._scale = style.scale;
            number._referenceCameraSize = look.rendering.constantScreenSize ? look.rendering.referenceCameraSize : 0f;
            number._lifetime = Mathf.Max(0.01f, style.lifetime);
            number._startedAt = Time.time;
            number.UpdatePose(0f);
        }

        private static SpriteRenderer Part(Transform parent, string name, Sprite sprite, DamageNumberLook look, int sortingOrder, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = look.rendering.material;
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void LateUpdate()
        {
            var elapsed = Time.time - _startedAt;
            var t = elapsed / _lifetime;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            UpdatePose(t);
            if (_staff != null) UpdateStaff(elapsed);
        }

        private void UpdateStaff(float elapsed)
        {
            var progress = _drawIn > 0f ? Mathf.Clamp01(elapsed / _drawIn) : 1f;
            var eased = 1f - (1f - progress) * (1f - progress);
            var index = Mathf.Clamp(Mathf.CeilToInt(eased * _staffSteps.Length) - 1, 0, _staffSteps.Length - 1);
            _staff.sprite = _staffSteps[index];
        }

        private void UpdatePose(float t)
        {
            // quick ease-out rise, holding opaque for the first half before fading.
            var eased = 1f - (1f - t) * (1f - t);
            var camera = Camera.main;
            // the number is a world object, so camera zoom would change its size on screen; undo that every frame.
            var zoom = camera != null && camera.orthographic && _referenceCameraSize > 0f
                ? camera.orthographicSize / _referenceCameraSize : 1f;
            transform.localScale = Vector3.one * (_scale * zoom);
            transform.position = _origin + Vector3.up * (_rise * eased * zoom);
            if (camera != null) transform.rotation = camera.transform.rotation;
            var color = _color;
            color.a *= t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
            foreach (var part in _renderers)
                if (part != null) part.color = color;
        }
    }
}
