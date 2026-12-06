using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game50033
{
    // Draws any shape as pixel art: a see-through area plus a fill that grows over the wind-up.
    // Each layer has a bright rim, a glow that fades inward, and a faint centre, all from one main colour.
    // Subclasses only say where they sit and what their shape is.
    public abstract class PixelTelegraph : BaseTelegraphEffect
    {
        [Header("Materials (URP/Unlit, Surface Type: Transparent)")]
        [SerializeField] private Material areaMaterial;
        [SerializeField] private Material fillMaterial;
        [SerializeField] private bool showFill = true;

        [Header("Pixels")]
        [SerializeField] private float heightAboveGround = 0.02f;
        [SerializeField, Min(1)] private int pixelsPerUnit = 16;   // match your sprites so the pixels look the same size
        [SerializeField, Min(16)] private int maxTextureSize = 1024;

        [Header("Look")]
        [SerializeField] private Color mainColor = new Color(0.86f, 0.05f, 0f, 1f);
        [SerializeField, Range(0f, 1f)] private float areaOpacity = 1f;   // the full danger zone
        [SerializeField, Range(0f, 1f)] private float fillOpacity = 1f;   // the part that grows
        [SerializeField, Min(0)] private int rimPixels = 1;               // bright line on the edge
        [SerializeField, Min(0.01f)] private float glowWidth = 1.2f;      // how far the glow reaches inward (units)
        [SerializeField, Min(0)] private int gradientSteps = 5;           // 0 = smooth fade, 4-6 = pixel-art bands

        [Header("Timing")]
        [SerializeField] private bool easeIn;                               // slow start, rushes at the end (falling feel)
        [SerializeField] private bool flash = true;
        [SerializeField, Range(0f, 1f)] private float flashStart = 0.85f;
        [SerializeField] private float flashInterval = 0.08f;

        private Transform _area, _fill;
        private Material _areaMat, _fillMat;
        private Texture2D _areaTex, _fillTex;

        private Color32[] _fillColors, _flashColors, _fillShown;
        private float[] _fillOrderValue;
        private int[] _fillOrder;          // shape pixels sorted by when they fill
        private int _filledCount;
        private bool _showingFlash;

        private float _duration, _elapsed;

        // ================================================== 
        // What each shape has to provide
        // ================================================== 

        // Position and rotate the telegraph, and remember the shape's size.
        protected abstract void Place(TelegraphInfo info);

        // Area the texture covers in local units: x = sideways, y = forward.
        protected abstract Rect LocalBounds { get; }

        // Is this local point inside the shape? If so: distance to the nearest edge (units)
        // and when it fills (0 = first, 1 = last).
        protected abstract bool Sample(Vector2 local, out float edgeDistance, out float fillOrder);

        // ================================================== 
        // Shared behaviour
        // ================================================== 

        protected virtual void Awake()
        {
            _areaMat = areaMaterial != null ? new Material(areaMaterial) : null;
            _fillMat = fillMaterial != null ? new Material(fillMaterial) : null;

            _area = CreateQuad("Area", _areaMat, heightAboveGround);
            _fill = CreateQuad("Fill", _fillMat, heightAboveGround + 0.01f);   // just above the area

            _fill.gameObject.SetActive(showFill);
        }

        public sealed override void Begin(TelegraphInfo info)
        {
            _duration = Mathf.Max(info.Duration, 0.01f);
            _elapsed = 0f;

            Place(info);
            Build();
            UpdateFill(0f, false);
        }

        protected virtual void Update()
        {
            _elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _duration);
            float fill = easeIn ? progress * progress : progress;
            bool flashOn = flash && progress >= flashStart && Mathf.FloorToInt(_elapsed / flashInterval) % 2 == 0;
            UpdateFill(fill, flashOn);
        }

        // Reveals fill pixels in order, so pixels keep their size whatever the shape.
        private void UpdateFill(float progress, bool flashOn)
        {
            if (!showFill || _fillTex == null) return;

            bool changed = false;
            Color32[] source = flashOn ? _flashColors : _fillColors;

            // switching between normal and flash colours: recolour everything already filled
            if (flashOn != _showingFlash)
            {
                _showingFlash = flashOn;
                for (int i = 0; i < _filledCount; i++)
                {
                    int index = _fillOrder[i];
                    _fillShown[index] = source[index];
                }
                changed = true;
            }

            // reveal any pixels whose turn has come
            while (_filledCount < _fillOrder.Length && _fillOrderValue[_fillOrder[_filledCount]] <= progress)
            {
                int index = _fillOrder[_filledCount];
                _fillShown[index] = source[index];
                _filledCount++;
                changed = true;
            }

            if (changed)
            {
                _fillTex.SetPixels32(_fillShown);
                _fillTex.Apply(false);
            }
        }
        // lighten > 0 = brighter but still the same hue, lighten < 0 = darker; alpha = how see-through
        private static Color Shade(Color baseColor, float lighten, float alpha)
        {
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);

            if (lighten >= 0f)
            {
                v = Mathf.Lerp(v, 1f, lighten);          // brighter
                s *= 1f - lighten * 0.5f;                // only slightly less saturated, so pink stays pink
            }
            else
            {
                v *= 1f + lighten;                       // darker
            }

            Color c = Color.HSVToRGB(h, s, v);
            c.a = alpha;
            return c;
        }

        // Builds the area and fill textures once per Begin, one texel per screen "pixel".
        private void Build()
        {
            DestroyTextures();

            Rect bounds = LocalBounds;
            int w = Mathf.Clamp(Mathf.RoundToInt(bounds.width * pixelsPerUnit), 2, maxTextureSize);
            int h = Mathf.Clamp(Mathf.RoundToInt(bounds.height * pixelsPerUnit), 2, maxTextureSize);
            float texelsPerUnit = Mathf.Min(w / bounds.width, h / bounds.height);
            int count = w * h;

            // solid band: lighter pink outline, solid main colour inside
            Color areaRim = Shade(mainColor, 0.45f, 1.00f * areaOpacity);
            Color areaGlow = Shade(mainColor, 0.20f, 0.95f * areaOpacity);
            Color areaCentre = Shade(mainColor, 0f, 0.95f * areaOpacity);

            Color fillRim = Shade(mainColor, 0.55f, 1.00f * fillOpacity);
            Color fillGlow = Shade(mainColor, 0.25f, 1.00f * fillOpacity);
            Color fillCentre = Shade(mainColor, -0.2f, 1.00f * fillOpacity);

            Color flashRim = Shade(mainColor, 0.90f, 1.00f * fillOpacity);
            Color flashGlow = Shade(mainColor, 0.85f, 1.00f * fillOpacity);
            Color flashCentre = Shade(mainColor, 0.80f, 1.00f * fillOpacity);

            var areaPixels = new Color32[count];   // default is fully transparent
            _fillColors = new Color32[count];
            _flashColors = new Color32[count];
            _fillShown = new Color32[count];
            _fillOrderValue = new float[count];
            var inside = new List<int>();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int index = y * w + x;
                    var local = new Vector2(
                        bounds.xMin + (x + 0.5f) * bounds.width / w,
                        bounds.yMin + (y + 0.5f) * bounds.height / h);

                    if (!Sample(local, out float edge, out float order)) continue;

                    int edgePixels = Mathf.FloorToInt(edge * texelsPerUnit);
                    areaPixels[index] = PickColor(edge, edgePixels, areaRim, areaGlow, areaCentre);
                    _fillColors[index] = PickColor(edge, edgePixels, fillRim, fillGlow, fillCentre);
                    _flashColors[index] = PickColor(edge, edgePixels, flashRim, flashGlow, flashCentre);
                    _fillOrderValue[index] = order;
                    inside.Add(index);
                }
            }

            _fillOrder = inside.ToArray();
            Array.Sort(_fillOrder, (a, b) => _fillOrderValue[a].CompareTo(_fillOrderValue[b]));
            _filledCount = 0;
            _showingFlash = false;

            _areaTex = NewTexture(w, h, areaPixels);
            _fillTex = NewTexture(w, h, _fillShown);
            if (_areaMat != null) _areaMat.mainTexture = _areaTex;
            if (_fillMat != null) _fillMat.mainTexture = _fillTex;

            // both quads cover exactly the texture's area
            var scale = new Vector3(bounds.width, bounds.height, 1f);
            _area.localScale = scale;
            _fill.localScale = scale;
            _area.localPosition = new Vector3(bounds.center.x, heightAboveGround, bounds.center.y);
            _fill.localPosition = new Vector3(bounds.center.x, heightAboveGround + 0.01f, bounds.center.y);
        }

        // bright rim on the edge, then a glow that fades into a faint centre
        private Color32 PickColor(float edgeUnits, int edgePixels, Color rim, Color glow, Color centre)
        {
            if (edgePixels < rimPixels) return rim;

            // 0 right inside the rim, 1 once we're glowWidth into the shape
            float t = Mathf.Clamp01(edgeUnits / glowWidth);
            if (gradientSteps > 0) t = Mathf.Floor(t * gradientSteps) / gradientSteps;

            // ease so the glow hugs the edge and the middle stays clear
            t = 1f - (1f - t) * (1f - t);
            return Color.Lerp(glow, centre, t);
        }

        private static Texture2D NewTexture(int w, int h, Color32[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,   // crisp, blocky pixels
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false);
            return tex;
        }

        private Transform CreateQuad(string quadName, Material material, float y)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = quadName;
            Destroy(quad.GetComponent<Collider>());   // visual only

            quad.layer = gameObject.layer;            // same layer as the prefab, so the pixel-art feature draws it
            quad.transform.SetParent(transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // lie flat, texture "up" = forward
            quad.transform.localPosition = new Vector3(0f, y, 0f);

            var renderer = quad.GetComponent<MeshRenderer>();
            if (material != null) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return quad.transform;
        }

        private void DestroyTextures()
        {
            if (_areaTex != null) Destroy(_areaTex);
            if (_fillTex != null) Destroy(_fillTex);
            _areaTex = null;
            _fillTex = null;
        }

        protected virtual void OnDestroy()
        {
            DestroyTextures();
            if (_areaMat != null) Destroy(_areaMat);
            if (_fillMat != null) Destroy(_fillMat);
        }
    }
}