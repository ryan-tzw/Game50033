namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class LightningDashTrail : MonoBehaviour
    {
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SilhouetteColorId = Shader.PropertyToID("_SilhouetteColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int ReleaseId = Shader.PropertyToID("_Release");

        private struct Afterimage
        {
            public SpriteRenderer Sprite;
            public float StartedAt;
        }

        private readonly Afterimage[] _afterimages = new Afterimage[8];
        private readonly LineRenderer[] _streaks = new LineRenderer[3];
        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private SpriteRenderer _sprite;
        private Material _lightningMaterial;
        private MaterialPropertyBlock _properties;
        private MaterialPropertyBlock _shroudProperties;
        private MeshRenderer _shroud;
        private Mesh _shroudMesh;
        private Camera _camera;
        private Vector3 _direction;
        private Vector3 _releaseOrigin;
        private float _releasedAt;
        private int _nextAfterimage;
        private bool _released;

        internal void Begin(Boss3Controller owner, SpriteRenderer sprite, Material material, Vector3 direction)
        {
            _owner = owner;
            _tuning = owner.Tuning;
            _sprite = sprite;
            _lightningMaterial = material;
            _direction = direction;
            _properties = new MaterialPropertyBlock();
            BeginStreaks();
            BeginShroud();
        }

        internal void Release(Vector3 position)
        {
            _released = true;
            _releaseOrigin = position;
            _releasedAt = Time.time;
            // The wake stays in the scene at the endpoint after the scheduler destroys the cast.
            transform.SetParent(null, true);
        }

        private void LateUpdate()
        {
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            var age = _released ? Time.time - _releasedAt : 0f;
            var fade = 1f - Mathf.Clamp01(age / _tuning.lightningDashAfterimageLifetime);
            PresentStreaks(fade, _released ? _releaseOrigin : _owner.transform.position);
            PresentShroud(age);

            if (_released && fade <= 0f && (!_shroud || !_shroud.enabled))
                Destroy(gameObject);
        }

        private void PresentStreaks(float fade, Vector3 position)
        {
            var side = Vector3.Cross(Vector3.up, _direction);
            for (var i = 0; i < _streaks.Length; i++)
            {
                var streak = _streaks[i];
                var head = position + side * ((i - 1) * 0.32f) + Vector3.up * (0.28f + i * 0.18f);
                var length = _tuning.lightningDashStreakLength * (i == 1 ? 1f : 0.66f);
                streak.SetPosition(0, head - _direction * length);
                streak.SetPosition(1, head - _direction * (length * 0.38f) + side * (i == 1 ? 0.06f : 0f));
                streak.SetPosition(2, head);
                _properties.Clear();
                _properties.SetFloat(FadeId, fade * (i == 1 ? 0.85f : 0.57f));
                streak.SetPropertyBlock(_properties);
                streak.enabled = fade > 0f;
            }
            foreach (var image in _afterimages)
            {
                if (!image.Sprite || !image.Sprite.enabled) continue;
                var alpha = 1f - Mathf.Clamp01((Time.time - image.StartedAt) / _tuning.lightningDashAfterimageLifetime);
                image.Sprite.enabled = alpha > 0f;
                _properties.Clear();
                _properties.SetColor(SilhouetteColorId, new Color(0.20f, 0.65f, 1f,
                    alpha * alpha * _tuning.lightningDashAfterimageOpacity));
                image.Sprite.SetPropertyBlock(_properties);
            }
        }

        private void BeginStreaks()
        {
            for (var i = 0; i < _streaks.Length; i++)
            {
                var streak = CreateStreak(i == 1 ? 0.18f : 0.11f);
                streak.widthCurve = AnimationCurve.Linear(0f, 0.18f, 1f, 1f);
                _streaks[i] = streak;
            }
        }

        private void BeginShroud()
        {
            if (!_tuning.lightningDashShroudMaterial || !_sprite) return;
            _camera = Camera.main;
            if (!_camera) return;

            // Queue 2500 puts this sprite-layer effect in the existing foreground pass.
            var effect = new GameObject("Lightning Dash Shroud") { layer = _sprite.gameObject.layer };
            effect.transform.SetParent(transform, false);
            _shroudMesh = new Mesh
            {
                name = "Lightning Dash Shroud",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f),
                    new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            effect.AddComponent<MeshFilter>().sharedMesh = _shroudMesh;
            _shroud = effect.AddComponent<MeshRenderer>();
            _shroud.sharedMaterial = _tuning.lightningDashShroudMaterial;
            _shroud.shadowCastingMode = ShadowCastingMode.Off;
            _shroud.receiveShadows = false;
            _shroudProperties = new MaterialPropertyBlock();
            _shroudProperties.SetColor(CoreColorId, _lightningMaterial.GetColor(CoreColorId));
            _shroudProperties.SetColor(GlowColorId, _lightningMaterial.GetColor(GlowColorId));
            _shroudProperties.SetFloat(FlowSpeedId, _tuning.lightningDashShroudFlowSpeed);
            _shroud.enabled = false;
        }

        private void PresentShroud(float age)
        {
            if (!_shroud) return;
            if (!_camera)
            {
                _shroud.enabled = false;
                return;
            }

            var fadeDuration = _tuning.lightningDashShroudFadeDuration;
            var release = !_released ? 0f : fadeDuration > 0f ? Mathf.Clamp01(age / fadeDuration) : 1f;
            var fade = 1f - release;
            _shroud.enabled = fade > 0f;
            if (fade <= 0f) return;

            // Project the committed movement onto the gameplay camera so the bow reads in all headings.
            var viewForward = _camera.transform.forward;
            var right = Vector3.ProjectOnPlane(_direction, viewForward).normalized;
            var up = Vector3.Cross(viewForward, right);
            var nose = _tuning.lightningDashShroudNose;
            var tail = _tuning.lightningDashShroudTail;
            var halfWidth = _tuning.lightningDashShroudHalfWidth;
            var morph = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.32f, release));
            var expansion = Mathf.Lerp(1f, _tuning.lightningDashShroudReleaseExpansion, Mathf.InverseLerp(0.18f, 1f, release));
            var centre = _released ? _releaseOrigin : _owner.transform.position;
            centre += Vector3.up * _tuning.lightningDashShroudHeight;
            centre += _direction * (_tuning.lightningDashShroudReleaseDistance * (1f - fade * fade));
            _shroud.transform.SetPositionAndRotation(centre + right * ((nose - tail) * 0.5f * (1f - morph)),
                Quaternion.LookRotation(viewForward, up));
            _shroud.transform.localScale = new Vector3(Mathf.Lerp(nose + tail, halfWidth * 2f, morph) * expansion,
                halfWidth * 2f * expansion, 1f);
            _shroudProperties.SetFloat(FadeId, fade);
            _shroudProperties.SetFloat(ReleaseId, release);
            _shroud.SetPropertyBlock(_shroudProperties);
        }

        internal void AddAfterimage(Vector3 position)
        {
            if (!_sprite || !_sprite.sprite || !_tuning.lightningDashAfterimageMaterial) return;
            ref var image = ref _afterimages[_nextAfterimage];
            _nextAfterimage = (_nextAfterimage + 1) % _afterimages.Length;
            if (!image.Sprite)
            {
                var snapshot = new GameObject("Lightning Dash Afterimage") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                snapshot.transform.SetParent(transform, false);
                image.Sprite = snapshot.AddComponent<SpriteRenderer>();
                image.Sprite.sharedMaterial = _tuning.lightningDashAfterimageMaterial;
                image.Sprite.shadowCastingMode = ShadowCastingMode.Off;
                image.Sprite.receiveShadows = false;
            }
            var source = _sprite.transform;
            image.Sprite.transform.SetPositionAndRotation(position + source.position - _owner.transform.position, source.rotation);
            image.Sprite.transform.localScale = source.lossyScale;
            image.Sprite.sprite = _sprite.sprite;
            image.Sprite.flipX = _sprite.flipX;
            image.Sprite.enabled = true;
            image.StartedAt = Time.time;
        }

        private LineRenderer CreateStreak(float width)
        {
            var child = new GameObject("Lightning Dash Streak") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = _lightningMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 3;
            line.numCapVertices = 4;
            line.widthMultiplier = width;
            return line;
        }

        private void OnDestroy()
        {
            if (_shroudMesh) Destroy(_shroudMesh);
        }
    }
}
