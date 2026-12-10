namespace Game50033
{
    using System;
    using UnityEngine;

    /// <summary>
    /// The shared look of every damage number: glyph strips per hit type, the material/layer they draw with,
    /// and the Resonance flourish (treble clef and fading staff). One asset under Assets/Tuning/Combat,
    /// referenced by every <see cref="HitEffect"/>; per-instrument size and motion stay on the HitEffect styles.
    /// Numbers draw at full resolution, outside the pixel-art pass, so the font stays smooth.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Damage Number Look", fileName = "DamageNumberLook")]
    public sealed class DamageNumberLook : ScriptableObject
    {
        public RenderingSettings rendering = new();
        public GlyphSettings glyphs = new();
        public ResonanceSettings resonance = new();

        [Serializable]
        public sealed class RenderingSettings
        {
            [Tooltip("Transparent, vertex-coloured material that ignores depth so numbers are never hidden by the target.")]
            public Material material;
            [Tooltip("A layer drawn by the renderer's full-resolution transparent pass, not by the pixel-art feature.")]
            public string layer = "TransparentFX";
            [Tooltip("Strip pixels per world unit at scale 1. Higher is smaller.")]
            [Min(1f)] public float pixelsPerUnit = 500f;
            [Tooltip("Sorting order of the staff; the clef and digits draw just above it.")]
            public int sortingOrder = 100;
            [Tooltip("Keep numbers the same size on screen whatever the camera zoom, in every scene and during zooms.")]
            public bool constantScreenSize = true;
            [Tooltip("Orthographic camera size at which numbers draw at their authored size. Other zooms are compensated.")]
            [Min(0.1f)] public float referenceCameraSize = 5f;
        }

        [Serializable]
        public sealed class GlyphSettings
        {
            [Tooltip("Characters in each strip, left to right in equal cells.")]
            public string order = "0123456789.";
            [Tooltip("Colours are baked in. Each cell is trimmed to its opaque columns, so the texture must be Read/Write.")]
            public Texture2D normal;
            [Tooltip("Big hits. Falls back to Normal when empty.")]
            public Texture2D big;
            [Tooltip("REV/RES hits. Falls back to Normal when empty.")]
            public Texture2D resonance;
            [Tooltip("Strip pixels between trimmed glyphs; negative overlaps the outlines.")]
            public float spacing = -5f;
        }

        [Serializable]
        public sealed class ResonanceSettings
        {
            public bool show = true;
            public Texture2D clef;
            [Tooltip("Clef centre relative to the number's left edge and vertical centre, in strip pixels.")]
            public Vector2 clefOffset = new(-38f, 3f);
            [Tooltip("Staff lines with their fade baked in, drawn in from left to right.")]
            public Texture2D staff;
            [Tooltip("Staff left edge (vertical centre) relative to the number's left edge, in strip pixels.")]
            public Vector2 staffOffset = new(-85f, 0f);
            [Tooltip("Seconds for the staff to draw in.")]
            [Min(0f)] public float drawInDuration = 0.18f;
            [Range(2, 64)] public int drawInSteps = 24;
        }

        public readonly struct GlyphSet
        {
            public readonly Sprite[] Sprites;
            public readonly float[] Widths; // world units at scale 1

            public GlyphSet(Sprite[] sprites, float[] widths)
            {
                Sprites = sprites;
                Widths = widths;
            }

            public bool IsValid => Sprites != null && Sprites.Length > 0;
        }

        // built from the textures on first use; cleared on edit so tuning applies live.
        [NonSerialized] private GlyphSet _normal, _big, _resonance;
        [NonSerialized] private Sprite _clef;
        [NonSerialized] private Sprite[] _staffSteps;

        public float UnitsPerPixel => 1f / rendering.pixelsPerUnit;

        public GlyphSet Glyphs(HitEffectRequest.Type type)
        {
            var normal = Build(ref _normal, glyphs.normal);
            return type switch
            {
                HitEffectRequest.Type.Big when glyphs.big != null => Build(ref _big, glyphs.big),
                HitEffectRequest.Type.Resonance when glyphs.resonance != null => Build(ref _resonance, glyphs.resonance),
                _ => normal
            };
        }

        public Sprite Clef()
        {
            if (_clef == null && resonance.clef != null)
                _clef = MakeSprite(resonance.clef, new Rect(0, 0, resonance.clef.width, resonance.clef.height), new Vector2(0.5f, 0.5f));
            return _clef;
        }

        /// <summary>Staff sprites of increasing width, pivoted on their left edge, for the draw-in.</summary>
        public Sprite[] StaffSteps()
        {
            var texture = resonance.staff;
            if (texture == null) return null;
            if (_staffSteps != null && _staffSteps.Length == resonance.drawInSteps) return _staffSteps;
            var steps = Mathf.Max(2, resonance.drawInSteps);
            _staffSteps = new Sprite[steps];
            for (var i = 0; i < steps; i++)
            {
                var width = Mathf.Max(1, Mathf.RoundToInt(texture.width * (i + 1) / (float)steps));
                _staffSteps[i] = MakeSprite(texture, new Rect(0, 0, width, texture.height), new Vector2(0f, 0.5f));
            }
            return _staffSteps;
        }

        private GlyphSet Build(ref GlyphSet cache, Texture2D strip)
        {
            if (cache.IsValid || strip == null) return cache;
            var count = Mathf.Max(1, glyphs.order.Length);
            var cell = strip.width / count;
            var pixels = strip.isReadable ? strip.GetPixels32() : null;
            if (pixels == null)
                Debug.LogWarning($"{name}: '{strip.name}' is not Read/Write, so glyphs use their full cells.", this);
            var sprites = new Sprite[count];
            var widths = new float[count];
            for (var i = 0; i < count; i++)
            {
                int min = 0, max = cell - 1;
                if (pixels != null) TrimColumns(pixels, strip.width, strip.height, i * cell, cell, out min, out max);
                var rect = new Rect(i * cell + min, 0, max - min + 1, strip.height);
                sprites[i] = MakeSprite(strip, rect, new Vector2(0.5f, 0.5f));
                widths[i] = rect.width * UnitsPerPixel;
            }
            cache = new GlyphSet(sprites, widths);
            return cache;
        }

        private static void TrimColumns(Color32[] pixels, int width, int height, int x0, int cell, out int min, out int max)
        {
            min = cell;
            max = -1;
            for (var x = 0; x < cell; x++)
            for (var y = 0; y < height; y++)
            {
                if (pixels[y * width + x0 + x].a <= 8) continue;
                if (x < min) min = x;
                if (x > max) max = x;
                break;
            }
            if (max < min)
            {
                min = 0;
                max = cell - 1;
            }
        }

        private Sprite MakeSprite(Texture2D texture, Rect rect, Vector2 pivot)
        {
            var sprite = Sprite.Create(texture, rect, pivot, rendering.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            return sprite;
        }

        private void OnValidate()
        {
            _normal = _big = _resonance = default;
            _clef = null;
            _staffSteps = null;
        }
    }
}
