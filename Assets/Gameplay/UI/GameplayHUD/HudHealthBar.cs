namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [UxmlElement]
    public partial class HudHealthBar : VisualElement
    {
        private VisualElement[] _hearts = System.Array.Empty<VisualElement>();
        private bool[] _filled = System.Array.Empty<bool>();
        private float[] _flashAmounts = System.Array.Empty<float>();
        private float[] _damagedAt = System.Array.Empty<float>();
        private int HeartCount => _hearts.Length;
        private GameplayHudTuning _tuning;
        private PlayerHealth _health;
        private Color _accent;
        private bool _dirty = true;
        private bool _wasAnimating;
        private float _displayedFill, _targetFill, _fillFrom, _fillStarted;

        public HudHealthBar()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += PaintBar;
            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                _dirty = true;
                if (_health != null) Refresh(_health, _accent);
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (_health != null)
                {
                    _health.HealthChanged -= OnHealthChanged;
                    _health.HealthReset -= ResetPresentation;
                }
                _health = null;
            });
        }

        public void Configure(GameplayHudTuning tuning)
        {
            _tuning = tuning;
            _dirty = true;
        }

        private void SetHeartCount(int count)
        {
            Clear();
            _hearts = new VisualElement[count];
            _filled = new bool[count];
            _flashAmounts = new float[count];
            _damagedAt = new float[count];
            for (var i = 0; i < HeartCount; i++)
            {
                _damagedAt[i] = float.NegativeInfinity;
                var heart = new VisualElement { name = "heart-" + i, pickingMode = PickingMode.Ignore };
                heart.style.position = Position.Absolute;
                Add(heart);
                _hearts[i] = heart;
                var index = i;
                heart.generateVisualContent += context => PaintHeart(context, index);
            }
        }

        public void Refresh(PlayerHealth health, Color accent)
        {
            if (_tuning == null || panel == null) return;
            if (_health != health)
            {
                if (_health != null)
                {
                    _health.HealthChanged -= OnHealthChanged;
                    _health.HealthReset -= ResetPresentation;
                }
                _health = health;
                if (_health != null)
                {
                    _health.HealthChanged += OnHealthChanged;
                    _health.HealthReset += ResetPresentation;
                }
                ResetPresentation();
            }

            RefreshGeometry(accent);
        }

        internal void ShowSample(int current, int capacity, Color accent)
        {
            SetHeartCount(capacity);
            _targetFill = _displayedFill = _fillFrom = (float)current / capacity;
            RegisterCallback<GeometryChangedEvent>(_ => RefreshGeometry(accent));
            RefreshGeometry(accent);
        }

        private void RefreshGeometry(Color accent)
        {
            if (_accent != accent) { _accent = accent; _dirty = true; }

            var now = Time.unscaledTime;
            var fill = EvaluateFill(now);
            if (_displayedFill != fill) { _displayedFill = fill; _dirty = true; }
            var width = BarWidth;
            var left = (contentRect.width - width) * 0.5f;
            var heartWidth = Mathf.Min(_tuning.heartWidth, width / Mathf.Max(1, HeartCount) * 0.7f);
            var heartHeight = _tuning.heartHeight * (heartWidth / _tuning.heartWidth);
            var filledHearts = Mathf.CeilToInt(_targetFill * HeartCount - 0.0001f);
            var active = false;
            for (var i = 0; i < HeartCount; i++)
            {
                _filled[i] = i < filledHearts;
                var elapsed = now - _damagedAt[i];
                var fade = _tuning.healthDamageFadeDuration > 0f ? Mathf.Clamp01(elapsed / _tuning.healthDamageFadeDuration) : 1f;
                var flash = fade < 1f ? 1f - Mathf.Clamp01(_tuning.healthDamageFadeEase != null ? _tuning.healthDamageFadeEase.Evaluate(fade) : fade) : 0f;
                if (_flashAmounts[i] != flash || _dirty) _hearts[i].MarkDirtyRepaint();
                _flashAmounts[i] = flash;
                var shake = Vector2.zero;
                if (elapsed < _tuning.healthShakeDuration)
                {
                    var progress = elapsed / _tuning.healthShakeDuration;
                    var strength = _tuning.healthShakeAmplitude * Mathf.Clamp01(_tuning.healthShakeDecay != null ? _tuning.healthShakeDecay.Evaluate(progress) : 1f - progress);
                    var phase = elapsed * _tuning.healthShakeFrequency * Mathf.PI * 2f;
                    shake = new Vector2(Mathf.Sin(phase + i * 0.8f), Mathf.Sin(phase * 1.3f + i * 1.1f)) * strength;
                    active = true;
                }
                active |= fade < 1f;
                if (_dirty)
                {
                    _hearts[i].style.width = heartWidth;
                    _hearts[i].style.height = heartHeight;
                    _hearts[i].style.left = left + width * (i + 0.5f) / HeartCount - heartWidth * 0.5f;
                    _hearts[i].style.top = (contentRect.height - heartHeight) * 0.5f;
                }
                _hearts[i].style.translate = new Translate(shake.x, shake.y);
            }
            if (_dirty || active || _wasAnimating) MarkDirtyRepaint();
            _wasAnimating = active;
            _dirty = false;
        }

        private void OnHealthChanged(int current, int maximum)
        {
            if (maximum != HeartCount)
            {
                ResetPresentation();
                return;
            }
            var next = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f;
            var previousHearts = Mathf.CeilToInt(_targetFill * HeartCount - 0.0001f);
            var nextHearts = Mathf.CeilToInt(next * HeartCount - 0.0001f);
            var now = Time.unscaledTime;
            _displayedFill = _fillFrom = EvaluateFill(now);
            _targetFill = next;
            _fillStarted = now;
            for (var i = 0; i < HeartCount; i++)
            {
                if (i >= nextHearts && i < previousHearts) _damagedAt[i] = now;
                else if (i < nextHearts) _damagedAt[i] = float.NegativeInfinity;
            }
            _dirty = true;
        }

        private void ResetPresentation()
        {
            var capacity = _health != null ? Mathf.Max(0, _health.MaxHealth) : 0;
            if (HeartCount != capacity) SetHeartCount(capacity);
            _targetFill = capacity > 0 ? Mathf.Clamp01((float)_health.CurrentHealth / capacity) : 0f;
            _displayedFill = _fillFrom = _targetFill;
            _fillStarted = Time.unscaledTime;
            for (var i = 0; i < HeartCount; i++) _damagedAt[i] = float.NegativeInfinity;
            _dirty = true;
        }

        private float EvaluateFill(float now)
        {
            var progress = _tuning.healthMeterDuration > 0f ? Mathf.Clamp01((now - _fillStarted) / _tuning.healthMeterDuration) : 1f;
            return progress >= 1f ? _targetFill : Mathf.Lerp(_fillFrom, _targetFill, Mathf.Clamp01(_tuning.healthMeterEase != null ? _tuning.healthMeterEase.Evaluate(progress) : progress));
        }

        private void PaintHeart(MeshGenerationContext context, int index)
        {
            if (_tuning == null) return;
            var painter = context.painter2D;
            var w = _hearts[index].contentRect.width;
            var h = _hearts[index].contentRect.height;
            if (w <= 0f || h <= 0f) return;
            var flash = _flashAmounts[index];
            painter.fillColor = Color.Lerp(_filled[index] ? _tuning.Foreground : _tuning.emptyHeart, Color.white, flash);
            painter.strokeColor = Color.Lerp(_filled[index] ? _tuning.heartOutlineColor : _tuning.emptyHeart, Color.white, flash);
            painter.lineWidth = _tuning.heartOutlineWidth;
            painter.lineJoin = LineJoin.Round;
            CrescendoDecorations.TraceHeart(painter, w, h, _tuning.heartNotchDepth, _tuning.heartBottomTaper);
            painter.Fill();
            if (_tuning.heartOutlineWidth > 0f) painter.Stroke();
        }

        private float BarWidth => _tuning.healthBarWidth > 0f ? _tuning.healthBarWidth
            : _tuning.iconSize * 4f + _tuning.dodgeIconSize + _tuning.iconGap * 4f;

        private void PaintBar(MeshGenerationContext context)
        {
            if (_tuning == null || HeartCount == 0) return;
            var painter = context.painter2D;
            var width = BarWidth;
            var start = (contentRect.width - width) * 0.5f;
            var height = _tuning.healthBarHeight;
            var top = (contentRect.height - height) * 0.5f;
            var border = Mathf.Min(_tuning.healthBorderWidth, height * 0.2f);
            var innerInset = border + 1f;
            var innerLeft = start + innerInset;
            var innerWidth = width - innerInset * 2f;
            var innerTop = top + innerInset;
            var innerBottom = top + height - innerInset;
            var innerHeight = innerBottom - innerTop;
            var pipWidth = innerWidth / HeartCount;
            var slant = Mathf.Min(innerHeight * 0.46f, pipWidth * 0.28f);

            painter.fillColor = _tuning.Foreground;
            PaintCapsule(start, top, width, height);
            painter.fillColor = _tuning.Ink;
            PaintCapsule(start + border, top + border, width - border * 2f, height - border * 2f);
            painter.fillColor = Color.Lerp(_tuning.emptyHeart, _accent, 0.14f);
            PaintCapsule(innerLeft, innerTop, innerWidth, innerHeight);
            painter.fillColor = _accent;
            PaintBand(0f, _displayedFill);

            for (var i = 0; i < HeartCount; i++)
            {
                if (_flashAmounts[i] <= 0f) continue;
                painter.fillColor = new Color(1f, 1f, 1f, _flashAmounts[i]);
                PaintBand((float)i / HeartCount, (float)(i + 1) / HeartCount);
            }

            painter.strokeColor = _tuning.Ink;
            painter.lineWidth = Mathf.Max(1.5f, border);
            for (var i = 1; i < HeartCount; i++)
            {
                var x = innerLeft + i * pipWidth;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x + slant, innerTop));
                painter.LineTo(new Vector2(x - slant, innerBottom));
                painter.Stroke();
            }

            void PaintBand(float from, float to)
            {
                if (to <= from) return;
                var left = innerLeft + from * innerWidth;
                var right = innerLeft + to * innerWidth;
                var leftRadius = from == 0f ? Mathf.Min(innerHeight * 0.5f, (right - left) * 0.5f) : 0f;
                var rightRadius = to == 1f ? Mathf.Min(innerHeight * 0.5f, (right - left) * 0.5f) : 0f;
                var leftSlant = from == 0f ? 0f : Mathf.Min(slant, from * innerWidth, (1f - from) * innerWidth);
                var rightSlant = to == 1f ? 0f : Mathf.Min(slant, to * innerWidth, (1f - to) * innerWidth);

                painter.BeginPath();
                painter.MoveTo(new Vector2(left + leftSlant + leftRadius, innerTop));
                painter.LineTo(new Vector2(right + rightSlant - rightRadius, innerTop));
                if (rightRadius > 0f)
                    painter.BezierCurveTo(new Vector2(right + rightRadius * 0.33f, innerTop),
                        new Vector2(right + rightRadius * 0.33f, innerBottom), new Vector2(right - rightRadius, innerBottom));
                else
                    painter.LineTo(new Vector2(right - rightSlant, innerBottom));
                painter.LineTo(new Vector2(left - leftSlant + leftRadius, innerBottom));
                if (leftRadius > 0f)
                    painter.BezierCurveTo(new Vector2(left - leftRadius * 0.33f, innerBottom), new Vector2(left - leftRadius * 0.33f, innerTop),
                        new Vector2(left + leftRadius, innerTop));
                painter.ClosePath();
                painter.Fill();
            }

            void PaintCapsule(float x, float y, float w, float h)
            {
                if (w <= 0f || h <= 0f) return;
                var radius = Mathf.Min(w, h) * 0.5f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x + radius, y));
                painter.LineTo(new Vector2(x + w - radius, y));
                painter.ArcTo(new Vector2(x + w, y), new Vector2(x + w, y + radius), radius);
                painter.ArcTo(new Vector2(x + w, y + h), new Vector2(x + w - radius, y + h), radius);
                painter.LineTo(new Vector2(x + radius, y + h));
                painter.ArcTo(new Vector2(x, y + h), new Vector2(x, y + h - radius), radius);
                painter.ArcTo(new Vector2(x, y), new Vector2(x + radius, y), radius);
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
