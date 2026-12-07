namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;
    using UnityEngine.Sprites;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Player), typeof(PlayerHealth), typeof(PlayerAbilities))]
    [DefaultExecutionOrder(350)]
    public sealed class PlayerDefensiveVfx : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer avatarRenderer;
        [SerializeField] private PlayerDefensiveVfxTuning tuning;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int SpriteRect = Shader.PropertyToID("_SpriteRect");
        private static readonly int SpriteUv = Shader.PropertyToID("_SpriteUV");
        private static readonly int Pose = Shader.PropertyToID("_Pose");
        private static readonly int Primary = Shader.PropertyToID("_Primary");
        private static readonly int Secondary = Shader.PropertyToID("_Secondary");
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Trace = Shader.PropertyToID("_Trace");

        private readonly List<Impact> _impacts = new();
        private readonly Stack<Impact> _available = new();
        private MaterialPropertyBlock _properties;
        private Player _player;
        private PlayerAbilities _abilities;
        private PlayerHealth _health;
        private Mesh _quad;
        private MeshRenderer _activation, _stamp, _echo;
        private Sprite _sprite;
        private Vector4 _rect, _uv;
        private float _lastContact = float.NegativeInfinity;

        private sealed class Impact
        {
            internal float time;
            internal MeshRenderer bloom, sharp, core;
        }

        private void Awake() => _properties = new MaterialPropertyBlock();

        private void OnEnable()
        {
            _player = GetComponent<Player>();
            _abilities = GetComponent<PlayerAbilities>();
            _health = GetComponent<PlayerHealth>();
            _abilities.DefensiveContact += OnContact;
            _abilities.DefensivePresentationReset += Clear;
            _health.Downed += Clear;
            _health.Revived += Clear;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDisable()
        {
            _abilities.DefensiveContact -= OnContact;
            _abilities.DefensivePresentationReset -= Clear;
            _health.Downed -= Clear;
            _health.Revived -= Clear;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Clear();
        }

        private void OnDestroy()
        {
            if (_quad) Destroy(_quad);
        }

        private void OnSceneChanged(Scene previous, Scene current) => Clear();

        private void Clear()
        {
            if (_activation) _activation.enabled = false;
            if (_stamp) _stamp.enabled = false;
            if (_echo) _echo.enabled = false;
            foreach (var impact in _impacts) Recycle(impact);
            _impacts.Clear();
            _lastContact = float.NegativeInfinity;
        }

        private void OnContact()
        {
            if (!CanPresent || _lastContact == Time.time) return;
            _lastContact = Time.time;
            if (!_available.TryPop(out var impact))
            {
                impact = new Impact
                {
                    bloom = CreateQuad("Defense bloom", -3),
                    sharp = CreateQuad("Defense outward contour", -2),
                    core = CreateQuad("Defense core contour", 0),
                };
            }
            impact.time = _lastContact;
            _impacts.Add(impact);
        }

        private void Recycle(Impact impact)
        {
            impact.bloom.enabled = impact.sharp.enabled = impact.core.enabled = false;
            _available.Push(impact);
        }

        private bool CanPresent => tuning && tuning.material && avatarRenderer && avatarRenderer.enabled
            && avatarRenderer.sprite && _player.isActiveAndEnabled && _player.HasActiveInput && !_health.IsDowned;

        private void LateUpdate()
        {
            if (!CanPresent)
            {
                Clear();
                return;
            }

            var (elapsed, remaining) = _abilities.DefensiveWindow;
            if (remaining > 0f || _impacts.Count > 0 || Time.time - _lastContact < tuning.stampEnd)
                RefreshSprite();

            if (remaining > 0f)
            {
                if (!_activation) _activation = CreateQuad("Defense window contour", -4);
                float duration = Mathf.Max(.001f, elapsed + remaining);
                float tail = Mathf.Min(tuning.fadeOut, duration * tuning.fadeOutWindowFraction);
                float opacity = Smooth(elapsed / tuning.fadeIn) * Smooth(remaining / tail)
                    * Mathf.Lerp(tuning.initialOpacity, tuning.finalOpacity, elapsed / duration);
                float scale = Mathf.Lerp(tuning.startScale, 1f, EaseOut(elapsed / tuning.settle));
                DrawContour(_activation, scale, tuning.contour, opacity, tuning.contourGlowWidth, opacity * .12f);
            }
            else if (_activation) _activation.enabled = false;

            for (int i = _impacts.Count - 1; i >= 0; i--)
            {
                var impact = _impacts[i];
                float age = Time.time - impact.time;
                if (age >= Mathf.Max(tuning.coreFade, tuning.bloomDuration, tuning.sharpFade))
                {
                    Recycle(impact);
                    _impacts.RemoveAt(i);
                    continue;
                }

                float bloom = EaseOut(age / tuning.bloomDuration);
                DrawContour(impact.bloom, Mathf.Lerp(1f, tuning.bloomScale, bloom), tuning.contour,
                    (1f - bloom) * tuning.bloomOpacity, tuning.bloomWidth, (1f - bloom) * .22f);
                float sharp = EaseOut(age / tuning.sharpExpansion);
                DrawContour(impact.sharp, Mathf.Lerp(1f, tuning.sharpScale, sharp), tuning.highlight,
                    (1f - Smooth(age / tuning.sharpFade)) * tuning.sharpOpacity, 0f, 0f);
                float core = 1f - Smooth(age / tuning.coreFade);
                DrawContour(impact.core, 1f, tuning.highlight, core, tuning.contourGlowWidth, core * .28f);
            }

            UpdateStamp(Time.time - _lastContact);
        }

        private void UpdateStamp(float age)
        {
            if (age < tuning.stampBegin || age >= tuning.stampEnd)
            {
                if (_stamp) _stamp.enabled = false;
                if (_echo) _echo.enabled = false;
                return;
            }

            if (!_stamp) _stamp = CreateQuad("Defense shield and checkmark", 2);
            float scale = age < tuning.stampOvershootAt
                ? Mathf.Lerp(tuning.stampStartScale, tuning.stampOvershootScale, EaseOut(Phase(age, tuning.stampBegin, tuning.stampOvershootAt)))
                : Mathf.Lerp(tuning.stampOvershootScale, 1f, Smooth(Phase(age, tuning.stampOvershootAt, tuning.stampSettleAt)));
            float opacity = Smooth(Phase(age, tuning.stampBegin, tuning.stampBegin + .025f))
                * (1f - Smooth(Phase(age, tuning.stampFadeStart, tuning.stampEnd)));
            float height = _rect.y + _rect.w + tuning.stampGap
                + tuning.stampRise * (.20833f * EaseOut((age - tuning.stampBegin) / .300f));
            DrawStamp(_stamp, scale, height - tuning.stampRise * (1f - EaseOut((age - tuning.stampBegin) / .110f)),
                opacity, tuning.contour, EaseOut(Phase(age, tuning.stampBegin, tuning.shieldDrawEnd)),
                Smooth(Phase(age, tuning.checkDrawStart, tuning.checkDrawEnd)),
                Smooth(Phase(age, tuning.shieldFillStart, tuning.shieldFillEnd)),
                1f - Mathf.Clamp01(Phase(age, tuning.stampBegin, tuning.stampSettleAt)));

            if (age >= tuning.echoStart && age < tuning.echoEnd)
            {
                if (!_echo) _echo = CreateQuad("Defense shield echo", 1);
                float progress = Phase(age, tuning.echoStart, tuning.echoEnd);
                DrawStamp(_echo, Mathf.Lerp(1f, tuning.echoScale, EaseOut(progress)), height,
                    (1f - Smooth(progress)) * tuning.echoOpacity, tuning.highlight, 1f, 0f, 0f, 0f);
            }
            else if (_echo) _echo.enabled = false;
        }

        private void RefreshSprite()
        {
            var sprite = avatarRenderer.sprite;
            if (_sprite != sprite)
            {
                _sprite = sprite;
                _uv = DataUtility.GetOuterUV(sprite);
            }

            var padding = DataUtility.GetPadding(sprite);
            Vector2 size = (sprite.rect.size - new Vector2(padding.x + padding.z, padding.y + padding.w)) / sprite.pixelsPerUnit;
            Vector2 origin = (new Vector2(padding.x, padding.y) - sprite.pivot) / sprite.pixelsPerUnit;
            if (avatarRenderer.flipX) origin.x = -origin.x - size.x;
            if (avatarRenderer.flipY) origin.y = -origin.y - size.y;
            _rect = new Vector4(origin.x, origin.y, size.x, size.y);
        }

        private void DrawContour(MeshRenderer renderer, float scale, Color color, float opacity, float glowWidth, float glowOpacity)
        {
            renderer.enabled = opacity > .001f || glowOpacity > .001f;
            if (!renderer.enabled) return;
            SetCommon(renderer);
            _properties.SetVector(Pose, new Vector4(scale, 0f, 0f, _sprite.pixelsPerUnit));
            _properties.SetVector(Shape, new Vector4(tuning.contourWidth, glowWidth, avatarRenderer.flipX ? 1f : 0f, avatarRenderer.flipY ? 1f : 0f));
            _properties.SetColor(Primary, ColorWithOpacity(color, opacity));
            _properties.SetColor(Secondary, ColorWithOpacity(tuning.contour, glowOpacity));
            renderer.SetPropertyBlock(_properties);
        }

        private void DrawStamp(MeshRenderer renderer, float scale, float height, float opacity, Color color,
            float outline, float check, float fill, float glow)
        {
            renderer.enabled = opacity > .001f;
            if (!renderer.enabled) return;
            SetCommon(renderer);
            _properties.SetVector(Pose, new Vector4(tuning.stampSize * scale, height, 1f, 1f));
            _properties.SetVector(Trace, new Vector4(outline, check, fill, glow));
            _properties.SetColor(Primary, ColorWithOpacity(color, opacity));
            _properties.SetColor(Secondary, ColorWithOpacity(tuning.highlight, opacity));
            _properties.SetColor("_ShieldFill", tuning.shieldFill);
            renderer.SetPropertyBlock(_properties);
        }

        private void SetCommon(MeshRenderer renderer)
        {
            _properties.Clear();
            _properties.SetTexture(MainTex, _sprite.texture);
            _properties.SetVector(SpriteRect, _rect);
            _properties.SetVector(SpriteUv, _uv);
            renderer.sortingLayerID = avatarRenderer.sortingLayerID;
        }

        private MeshRenderer CreateQuad(string label, int order)
        {
            if (!_quad)
            {
                _quad = new Mesh { name = "Defensive effect quad" };
                _quad.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
                _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
                _quad.UploadMeshData(true);
            }

            var go = new GameObject(label) { layer = avatarRenderer.gameObject.layer };
            go.transform.SetParent(avatarRenderer.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = order > 0 && tuning.stampMaterial ? tuning.stampMaterial : tuning.material;
            renderer.sortingOrder = avatarRenderer.sortingOrder + order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private static float Phase(float time, float start, float end) => (time - start) / Mathf.Max(.001f, end - start);
        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);
        private static float EaseOut(float t)
        {
            float left = 1f - Mathf.Clamp01(t);
            return 1f - left * left * left;
        }

        private Color ColorWithOpacity(Color color, float opacity)
        {
            color.a *= opacity * avatarRenderer.color.a;
            return color;
        }
    }
}
