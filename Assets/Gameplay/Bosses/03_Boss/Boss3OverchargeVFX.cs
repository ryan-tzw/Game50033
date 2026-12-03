using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal sealed class Boss3OverchargeVFX : MonoBehaviour
    {
        private static readonly int OverchargeId = Shader.PropertyToID("_BossOvercharge");
        private static readonly int ChannelGlowId = Shader.PropertyToID("_DashGlow");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int JaggednessId = Shader.PropertyToID("_Jaggedness");
        private static readonly int DistortionId = Shader.PropertyToID("_Distortion");
        private const int AmbientCount = 8;
        private const int BurstArcCount = 6;
        private const int BurstSparkCount = 20;
        private const int ResidualSparkCount = 6;
        private const float FlashDuration = 0.05f;
        private const float SparkReleaseProgress = 0.28f;

        private struct Discharge
        {
            public LineRenderer Line;
            public float StartsAt;
            public float Lifetime;
            public float ResidualDuration;
            public float Width;
            public Vector3 Start;
            public Vector2 BodyOffset;
            public Vector3 Span;
            public Vector3 Bend;
            public bool IsSpark;
        }

        private readonly Discharge[] _discharges = new Discharge[AmbientCount + BurstArcCount + BurstSparkCount];
        private MaterialPropertyBlock _spriteProperties;
        private MaterialPropertyBlock _lineProperties;
        private System.Random _random;
        private SpriteRenderer _sprite;
        private Boss3Tuning _tuning;
        private Transform _view;
        private float _nextArc;
        private float _nextSpark;
        private float _noiseSeed;
        private float _releasedAt = float.NegativeInfinity;
        private float _burstDuration;
        private float _priorFlash;
        private float _appliedFlash;
        private Color _priorFlashColor;
        private bool _ownsFlash;

        internal void Begin(SpriteRenderer sprite, Boss3Tuning tuning)
        {
            _spriteProperties = new MaterialPropertyBlock();
            _lineProperties = new MaterialPropertyBlock();
            _sprite = sprite;
            _tuning = tuning;
            _view = Camera.main ? Camera.main.transform : null;
            _random = new System.Random(GetInstanceID());
            _noiseSeed = Range(1f, 100f);
            _nextArc = Time.time + Range(0.1f, 0.35f);
            _nextSpark = Time.time + Range(0.15f, 0.45f);
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (layer < 0 || !_tuning.phaseLightningMaterial) return;

            for (var i = 0; i < _discharges.Length; i++)
            {
                var child = new GameObject("Overcharged Discharge") { layer = layer };
                child.transform.SetParent(transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.sharedMaterial = _tuning.phaseLightningMaterial;
                var burstArc = i >= AmbientCount && i < AmbientCount + BurstArcCount;
                line.positionCount = burstArc ? 7 : 4;
                line.numCornerVertices = burstArc ? 2 : 0;
                line.useWorldSpace = true;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _discharges[i].Line = line;
            }
        }

        internal void Release()
        {
            if (!_sprite || _tuning.phaseOverloadBurstBrightness <= 0f) return;
            _releasedAt = Time.time;
            _burstDuration = Mathf.Max(0.01f, _tuning.phaseOverloadBurstDuration);
            var right = _view ? _view.right : Vector3.right;
            var up = _view ? _view.up : Vector3.up;
            var origin = Torso();
            var rotation = Range(0f, 2f * Mathf.PI);
            for (var i = AmbientCount; i < _discharges.Length; i++)
            {
                ref var discharge = ref _discharges[i];
                if (!discharge.Line) continue;
                var spark = i >= AmbientCount + BurstArcCount;
                var index = i - AmbientCount - (spark ? BurstArcCount : 0);
                var count = spark ? BurstSparkCount : BurstArcCount;
                var angle = rotation + (index + Range(-0.43f, 0.43f)) * (2f * Mathf.PI / count);
                var outward = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var tangent = Vector3.Cross(right, up);
                var reach = _tuning.phaseOverloadBurstReach * (spark ? Range(0.38f, 0.95f) : Range(0.8f, 1.16f));
                discharge.Start = origin + outward * Range(0f, 0.08f);
                discharge.StartsAt = _releasedAt;
                discharge.Lifetime = _burstDuration * (spark ? Range(0.55f, 1f) : Range(0.70f, 0.95f));
                discharge.ResidualDuration = spark && index % 3 == 0 && index / 3 < ResidualSparkCount
                    ? _tuning.phaseOverloadResidualDuration * Range(0.72f, 1f) : 0f;
                discharge.IsSpark = spark;
                discharge.Span = outward * reach;
                discharge.Bend = Vector3.Cross(tangent, outward) * reach * (spark ? Range(-0.025f, 0.025f) : Range(0.09f, 0.19f));
                discharge.Width = spark ? Range(0.06f, 0.11f) : Range(0.15f, 0.23f);
                discharge.Line.widthMultiplier = discharge.Width;
            }
        }

        internal void BeginShutdown()
        {
            HideDischarges();
            _releasedAt = float.NegativeInfinity;
            _nextSpark = 0f;
        }

        internal void Present() => Present(Time.time, null);

        internal void PresentShutdown(float age, float strength) => Present(age, strength);

        private void Present(float now, float? shutdownStrength)
        {
            if (!_sprite || !_sprite.enabled || !_sprite.gameObject.activeInHierarchy || !_sprite.sprite)
            {
                HideDischarges();
                if (_sprite && _ownsFlash)
                {
                    _sprite.GetPropertyBlock(_spriteProperties);
                    SetReleaseFlash(float.PositiveInfinity);
                    _sprite.SetPropertyBlock(_spriteProperties);
                }
                return;
            }

            _sprite.GetPropertyBlock(_spriteProperties);
            var channel = Mathf.Clamp01(_spriteProperties.GetFloat(ChannelGlowId) * 2f);
            var sinceRelease = now - _releasedAt;
            var balance = sinceRelease < _burstDuration ? 1f : Mathf.Lerp(1f, _tuning.phaseOverchargeDuringChannel, channel);
            var flicker = Mathf.PerlinNoise(_noiseSeed, now * 2.8f);
            var intensity = shutdownStrength
                ?? _tuning.phaseOverchargeIntensity * balance * Mathf.Lerp(0.76f, 1.12f, flicker);
            var rim = shutdownStrength.HasValue ? 0f : intensity;
            var texture = _sprite.sprite.texture;
            _spriteProperties.SetVector(OverchargeId, new Vector4(1f / texture.width, 1f / texture.height,
                rim, rim * 0.32f));
            SetReleaseFlash(sinceRelease);
            _sprite.SetPropertyBlock(_spriteProperties);

            var right = _view ? _view.right : Vector3.right;
            var up = _view ? _view.up : Vector3.up;
            var forward = _view ? _view.forward : Vector3.forward;
            // match the sprite's billboard in screen space and its upright geometry for depth testing.
            var spriteTransform = _sprite.transform;
            var bodyOrigin = spriteTransform.position - forward * 0.08f;
            var spriteRight = spriteTransform.TransformVector(Vector3.right);
            var spriteUp = spriteTransform.TransformVector(Vector3.up);
            var horizontal = (right * spriteRight.magnitude + forward * Vector3.Dot(spriteRight, forward))
                * (_sprite.flipX ? -1f : 1f);
            var vertical = up * spriteUp.magnitude + forward * Vector3.Dot(spriteUp, forward);
            var activity = (shutdownStrength ?? balance) * Mathf.Lerp(0.7f, 1.3f, flicker);
            if (!shutdownStrength.HasValue && intensity > 0f && _tuning.phaseOverchargeArcRate > 0f && now >= _nextArc)
            {
                Emit(now, right, up, spark: false);
                _nextArc = now + Range(0.53f, 1.55f) / (_tuning.phaseOverchargeArcRate * Mathf.Max(0.01f, activity));
            }
            if (intensity > 0f && _tuning.phaseOverchargeSparkRate > 0f && now >= _nextSpark)
            {
                Emit(now, right, up, spark: true);
                _nextSpark = now + Range(0.48f, 1.5f) / (_tuning.phaseOverchargeSparkRate * Mathf.Max(0.01f, activity));
            }

            for (var i = 0; i < _discharges.Length; i++)
            {
                ref var discharge = ref _discharges[i];
                var line = discharge.Line;
                if (!line || discharge.Lifetime <= 0f) continue;
                var age = now - discharge.StartsAt;
                if (age >= discharge.Lifetime + discharge.ResidualDuration)
                {
                    line.enabled = false;
                    continue;
                }

                if (i >= AmbientCount)
                {
                    PresentBurst(discharge, age);
                    continue;
                }

                var progress = Mathf.Clamp01(age / discharge.Lifetime);
                if (!discharge.IsSpark || progress <= SparkReleaseProgress)
                    discharge.Start = bodyOrigin + horizontal * discharge.BodyOffset.x + vertical * discharge.BodyOffset.y;

                var travel = Mathf.InverseLerp(SparkReleaseProgress, 1f, progress);
                var start = discharge.Start + (discharge.IsSpark ? discharge.Span * (travel * 1.25f) : Vector3.zero);
                var length = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(progress / SparkReleaseProgress));
                var span = discharge.Span * (discharge.IsSpark ? length * (1f - travel * 0.62f) : 1f);
                line.SetPosition(0, start);
                line.SetPosition(1, start + span * 0.33f + discharge.Bend);
                line.SetPosition(2, start + span * 0.64f - discharge.Bend * 0.64f);
                line.SetPosition(3, start + span);
                _lineProperties.SetFloat(GlowIntensityId, 0.72f);
                _lineProperties.SetFloat(JaggednessId, 0.055f);
                _lineProperties.SetFloat(DistortionId, 0.015f);
                _lineProperties.SetFloat(FadeId, Mathf.Clamp01(intensity * (1f - progress) * 1.3f));
                line.SetPropertyBlock(_lineProperties);
                line.enabled = intensity > 0f;
            }
        }

        private void PresentBurst(Discharge discharge, float age)
        {
            var line = discharge.Line;
            var progress = Mathf.Clamp01(age / discharge.Lifetime);
            var expansionDuration = Mathf.Min(0.05f, discharge.Lifetime * 0.5f);
            var expansion = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / expansionDuration), 2f);
            var fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 1f, progress));
            if (discharge.IsSpark)
            {
                var residual = discharge.ResidualDuration > 0f
                    ? Mathf.Clamp01((age - discharge.Lifetime) / discharge.ResidualDuration) : 0f;
                var travel = 1f - (1f - progress) * (1f - progress);
                if (discharge.ResidualDuration > 0f)
                {
                    travel += 0.24f * residual * residual * (3f - 2f * residual);
                    fade = Mathf.Lerp(0.48f, 1f, fade) * (1f - residual) * (1f - 0.45f * residual);
                    line.widthMultiplier = discharge.Width * Mathf.Lerp(1f, 0.62f, residual);
                }
                var start = discharge.Start + discharge.Span * travel;
                var endLength = discharge.ResidualDuration > 0f ? 0.085f : 0.055f;
                var streak = discharge.Span * Mathf.Lerp(0.27f, endLength, progress) * Mathf.Lerp(1f, 0.55f, residual);
                line.SetPosition(0, start);
                line.SetPosition(1, start + streak * 0.33f + discharge.Bend);
                line.SetPosition(2, start + streak * 0.67f);
                line.SetPosition(3, start + streak);
            }
            else
            {
                var reach = Mathf.Lerp(0.26f, 1f, expansion);
                for (var point = 0; point < line.positionCount; point++)
                {
                    var t = point / (float)(line.positionCount - 1);
                    var jag = point % 2 == 0 ? -0.64f : 1f;
                    var bend = discharge.Bend * (jag * Mathf.Sin(t * Mathf.PI));
                    line.SetPosition(point, discharge.Start + (discharge.Span * t + bend) * reach);
                }
            }

            _lineProperties.SetFloat(FadeId, fade);
            _lineProperties.SetFloat(GlowIntensityId, _tuning.phaseOverloadBurstBrightness * fade);
            _lineProperties.SetFloat(JaggednessId, discharge.IsSpark ? 0.018f : 0.06f);
            _lineProperties.SetFloat(DistortionId, 0.016f);
            line.SetPropertyBlock(_lineProperties);
            line.enabled = true;
        }

        private void SetReleaseFlash(float elapsed)
        {
            var current = _spriteProperties.GetFloat(FlashAmountId);
            if (elapsed < FlashDuration)
            {
                if (!_ownsFlash)
                {
                    _priorFlashColor = _spriteProperties.GetColor(FlashColorId);
                    if (_priorFlashColor == default)
                        _priorFlashColor = _sprite.sharedMaterial.GetColor(FlashColorId);
                    _priorFlash = current;
                    _ownsFlash = true;
                }
                else if (!Mathf.Approximately(current, _appliedFlash)) _priorFlash = current;

                _appliedFlash = Mathf.Max(_priorFlash, 1f - Mathf.Clamp01(elapsed / FlashDuration));
                _spriteProperties.SetFloat(FlashAmountId, _appliedFlash);
                _spriteProperties.SetColor(FlashColorId, new Color(0.94f, 1.02f, 1.34f));
            }
            else if (_ownsFlash)
            {
                if (Mathf.Approximately(current, _appliedFlash)) _spriteProperties.SetFloat(FlashAmountId, _priorFlash);
                _spriteProperties.SetColor(FlashColorId, _priorFlashColor);
                _ownsFlash = false;
            }
        }

        private Vector3 Torso()
        {
            // sprite bounds include the padded animation canvas, so use the foot pivot as the reference.
            return _sprite.transform.TransformPoint(0f, 0.61f, 0f)
                + (_view ? -_view.forward : Vector3.back) * 0.15f;
        }

        private void Emit(float now, Vector3 right, Vector3 up, bool spark)
        {
            for (var i = 0; i < AmbientCount; i++)
            {
                ref var discharge = ref _discharges[i];
                if (!discharge.Line || now < discharge.StartsAt + discharge.Lifetime) continue;

                var angle = Range(0f, Mathf.PI * 2f);
                var outwards = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var tangent = -right * Mathf.Sin(angle) + up * Mathf.Cos(angle);
                var direction = outwards * Range(0.6f, 1f) + tangent * Range(-0.6f, 0.6f);
                if (!spark && Range(0f, 1f) < 0.55f) direction = tangent + outwards * Range(-0.28f, 0.32f);
                discharge.StartsAt = now;
                discharge.Lifetime = spark ? Range(0.17f, 0.34f) : Range(0.085f, 0.19f);
                discharge.BodyOffset = new Vector2(Range(0.015f, 0.065f), Range(0.53f, 0.63f));
                discharge.IsSpark = spark;
                discharge.Span = direction.normalized * (spark ? Range(0.17f, 0.27f) : Range(0.20f, 0.41f));
                discharge.Bend = tangent * (spark ? Range(-0.027f, 0.027f) : Range(-0.1f, 0.1f))
                    + outwards * Range(-0.05f, 0.06f);
                discharge.Line.widthMultiplier = spark ? Range(0.065f, 0.10f) : Range(0.078f, 0.13f);
                return;
            }
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void HideDischarges()
        {
            for (var i = 0; i < _discharges.Length; i++)
            {
                if (_discharges[i].Line) _discharges[i].Line.enabled = false;
                _discharges[i].Lifetime = 0f;
            }
        }

        private void OnDisable()
        {
            HideDischarges();
            if (!_sprite) return;
            _sprite.GetPropertyBlock(_spriteProperties);
            SetReleaseFlash(float.PositiveInfinity);
            _spriteProperties.SetVector(OverchargeId, Vector4.zero);
            _sprite.SetPropertyBlock(_spriteProperties);
        }
    }
}
