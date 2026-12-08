using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Game50033.DiscordanceVisualFeedback;

namespace Game50033
{
    // Study 09 uses the filled ribbon as a mask, while its spray has its own footprint.
    internal sealed class DiscordanceMeterInk : VisualElement
    {
        private readonly DiscordanceVisualTuning _tuning;
        private readonly float _slant;
        private readonly List<Vector2> _mask = new(24);
        private List<Vector2> _polygon = new(48);
        private List<Vector2> _scratch = new(48);
        private Painter2D _painter;
        private Vector2 _scale;
        private float _width, _height, _time, _energy, _fraction, _pulse, _release, _before, _after;
        private int _level;

        internal DiscordanceMeterInk(DiscordanceVisualTuning tuning, float slant)
        {
            _tuning = tuning;
            _slant = slant;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            generateVisualContent += Draw;
        }

        internal bool Present(int level, float fraction, float pulse, float release, float before, float after)
        {
            var visible = level > 0 || release < 1f;
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return false;
            _level = level;
            _fraction = fraction;
            _pulse = pulse;
            _release = release;
            _before = before;
            _after = after;
            _time = Time.time * _tuning.motionSpeed;
            _energy = _tuning.Intensity(level) * Mathf.Lerp(1f, 1f - _tuning.resonanceSuppression, 1f - Ease(release));
            MarkDirtyRepaint();
            return true;
        }

        private void Draw(MeshGenerationContext context)
        {
            _painter = context.painter2D;
            _width = contentRect.width;
            _height = contentRect.height;
            if (_width <= 0f || _height <= 0f) return;
            _scale = new Vector2(_width / 468f, _height / 18f);

            // The afterimage is the actual removed range. A refill can cover it while it fades.
            var visibleEdge = Mathf.Max(_fraction, _after);
            if (_release < 1f && _before > visibleEdge)
            {
                BuildMask(_before);
                _polygon.Clear();
                _polygon.AddRange(_mask);
                var x = _width * visibleEdge;
                var slant = Mathf.Min(_slant, _width * visibleEdge * .4f);
                Clip(new Vector2(x, 0f), new Vector2(x - slant, _height), keepRight: true);
                Paint(_tuning.lilacInk, .58f * (1f - Ease(_release)));
            }

            if (_fraction <= .001f) return;
            BuildMask(_fraction);
            if (_energy > .001f)
            {
                DrawOverprint();
                DrawBrushes();
                var amplitude = 2f + Mathf.Min(1.6f, _energy) * 3.8f;
                DrawTrace(92f, -3f - _energy * 2f, amplitude * .8f, .65f + _energy * .4f, _tuning.darkInk, _energy * .8f);
                DrawTrace(13f, 4f + _energy * 5f, amplitude, 2.6f + _energy * .55f, _tuning.brightInk, _energy * .45f);
                DrawTrace(13f, 4f + _energy * 5f, amplitude, .85f + _energy * .65f, _tuning.lilacInk, _energy * .9f);
                var edge = _width * _fraction;
                Blade(new Vector2(edge - .7f, 0f), new Vector2(edge - Mathf.Min(_slant, edge * .4f) - .7f, _height),
                    .7f + _energy * .7f, _tuning.lilacInk, .7f * _energy, true);
                DrawSpray();
            }

            if (_pulse < 1f)
                DrawSweep(_pulse, 24f, .7f * (1f - Ease(_pulse)) * _tuning.thresholdPulseStrength);
            if (_release < 1f)
                DrawSweep(_release, 9f, .74f * (1f - Ease(_release)));
        }

        private void DrawOverprint()
        {
            var phase = .5f + .5f * Mathf.Sin(_time * 19f);
            var shift = (.6f + (_level >= 3 ? 1.1f : 0f)) * _energy * phase
                + (1f - Ease(_pulse)) * 1.8f;
            _polygon.Clear();
            foreach (var point in _mask) _polygon.Add(point + new Vector2(shift * 2f, shift));
            Clip(new Vector2(0f, _height), new Vector2(_width, _height));
            Paint(_tuning.brightInk, Mathf.Min(.8f, _energy * .65f));
        }

        private void DrawBrushes()
        {
            for (var i = 0; i < 12; i++)
            {
                var v = Hash(i + 3f);
                var x = Mathf.Repeat(i * 49f + _time * (66f + v * 70f + _energy * 75f), 575f) - 42f;
                var length = 28f + v * 42f + _energy * 14f;
                var slant = 11f + v * 9f;
                Brush(x - 9f, length * .82f, 2.5f + _energy * 2f, 14f, i + 31f, _tuning.darkInk, _energy * .55f);
                Brush(x, length, 1.3f + _energy * 1.7f, slant, i,
                    Color.Lerp(_tuning.brightInk, _tuning.lilacInk, v * .65f), _energy * .72f);
            }
        }

        private void Brush(float x, float length, float thickness, float slant, float seed, Color tint, float opacity)
        {
            if (x + length < 0f || x - length > 468f * _fraction) return;
            _polygon.Clear();
            for (var j = 0; j <= 6; j++) _polygon.Add(BrushEdge(j, -1f));
            for (var j = 6; j >= 0; j--) _polygon.Add(BrushEdge(j, 1f));
            PaintClipped(tint, opacity);

            Vector2 BrushEdge(int index, float side)
            {
                var u = index / 6f;
                var taper = Mathf.Sin(u * Mathf.PI);
                return Scale(x + (u - .5f) * length + slant * (u - .5f),
                    9f - (u - .5f) * 12f + side * thickness * Mathf.Max(0f, taper) * (.75f + .25f * Hash(seed + index)));
            }
        }

        private void DrawTrace(float seed, float speed, float amplitude, float thickness, Color tint, float opacity)
        {
            var phase = _time * speed;
            var first = Mathf.FloorToInt(phase);
            var last = Mathf.CeilToInt(phase + 52f * _fraction);
            _polygon.Clear();
            for (var i = first; i <= last; i++) _polygon.Add(TracePoint(i, -thickness));
            for (var i = last; i >= first; i--) _polygon.Add(TracePoint(i, thickness));
            PaintClipped(tint, opacity);

            Vector2 TracePoint(int i, float offset) => Scale((i - phase) * 9f,
                9f + offset + (Hash(i + seed) * 2f - 1f) * amplitude);
        }

        private void DrawSpray()
        {
            var stagePower = _level >= 3 ? .95f : _level == 2 ? .65f : .2f;
            var power = Mathf.Min(2f, _energy * _tuning.meterSpray
                + (1f - Ease(_pulse)) * .32f * _tuning.thresholdPulseStrength) * stagePower;
            var phase = _time * (1.6f + (_level >= 2 ? .6f : 0f) + (_level >= 3 ? .75f : 0f));
            var beat = Mathf.Pow(.5f + .5f * Mathf.Sin(phase * 2f * Mathf.PI), 5f);
            for (var j = 0; j < 29; j++)
            {
                var id = j + 3f;
                var clock = _time * (.85f + Hash(id + 4f) * .7f) + Hash(id + 8f);
                var cycle = Mathf.Floor(clock);
                var life = clock - cycle;
                var seed = id + cycle * 41f;
                if (Hash(id + 19f) > Mathf.Min(1f, power * .8f)) continue;
                var direction = Hash(seed + 5f) > .2f ? 1f : -1f;
                var length = (4f + Hash(seed + 2f) * 10f) * power * .8f;
                var travel = (5f + Hash(seed + 3f) * 13f) * power * life;
                var start = Hash(seed + 11f) * Mathf.Max(0f, 468f * _fraction - 8f);
                var y = 21f + travel * .65f + beat * 2f;
                var x = start + direction * travel * .6f;
                var alpha = Ease(life / .1f) * (1f - Ease((life - .45f) / .55f))
                    * Mathf.Min(1f, power) * (1f - Ease((y - 38f) / 14f));
                Blade(Scale(x, y), Scale(x + direction * length * (1f - life * .55f), y + length * .52f),
                    (.65f + Hash(seed + 9f) * 1.15f) * power * _scale.y,
                    Color.Lerp(_tuning.violetInk, _tuning.lilacInk, Hash(seed + 13f)), alpha, false);
            }
        }

        private void DrawSweep(float progress, float width, float opacity)
        {
            var x = progress * _width;
            for (var i = -2; i <= 2; i++)
            {
                var left = x + i * width * _scale.x;
                var right = left + width * _scale.x;
                Quad(new Vector2(left, 0f), new Vector2(right, 0f),
                    new Vector2(right, _height), new Vector2(left, _height));
                PaintClipped(_tuning.sweepInk, opacity * Mathf.Exp(-i * i * .9f));
            }
        }

        private Vector2 Scale(float x, float y) => Vector2.Scale(new Vector2(x, y), _scale);

        private void Blade(Vector2 a, Vector2 b, float width, Color tint, float opacity, bool clip)
        {
            var axis = b - a;
            var side = Vector2.Perpendicular(axis).normalized * width;
            Quad(a, a + axis * .29f + side, b, a + axis * .58f - side * .55f);
            if (clip) PaintClipped(tint, opacity);
            else Paint(tint, opacity);
        }

        private void BuildMask(float fraction)
        {
            // Match CrescendoDecorations.PaintRibbon's rounded, slanted fill.
            var width = _width * fraction;
            var slant = Mathf.Min(_slant, width * .4f);
            var round = Mathf.Min(_height * .48f, Mathf.Min(width * .16f, (width - slant) * .45f));
            var a = new Vector2(slant, 0f);
            var b = new Vector2(width, 0f);
            var c = new Vector2(width - slant, _height);
            var d = new Vector2(0f, _height);
            _mask.Clear();
            Corner(d, a, b);
            Corner(a, b, c);
            Corner(b, c, d);
            Corner(c, d, a);

            void Corner(Vector2 previous, Vector2 corner, Vector2 next)
            {
                var from = corner + (previous - corner).normalized * round;
                var to = corner + (next - corner).normalized * round;
                for (var i = 0; i <= 4; i++)
                {
                    var t = i * .25f;
                    _mask.Add(Vector2.Lerp(Vector2.Lerp(from, corner, t), Vector2.Lerp(corner, to, t), t));
                }
            }
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            _polygon.Clear();
            _polygon.Add(a);
            _polygon.Add(b);
            _polygon.Add(c);
            _polygon.Add(d);
        }

        private void PaintClipped(Color tint, float opacity)
        {
            for (var i = 0; i < _mask.Count && _polygon.Count > 2; i++)
                Clip(_mask[i], _mask[(i + 1) % _mask.Count]);
            Paint(tint, opacity);
        }

        private void Clip(Vector2 from, Vector2 to, bool keepRight = false)
        {
            if (_polygon.Count == 0) return;
            var normal = Vector2.Perpendicular(to - from);
            if (keepRight) normal = -normal;
            _scratch.Clear();
            var previous = _polygon[_polygon.Count - 1];
            var lastDistance = Vector2.Dot(previous - from, normal);
            foreach (var point in _polygon)
            {
                var distance = Vector2.Dot(point - from, normal);
                if ((distance < 0f) != (lastDistance < 0f))
                    _scratch.Add(Vector2.LerpUnclamped(previous, point, lastDistance / (lastDistance - distance)));
                if (distance >= 0f) _scratch.Add(point);
                previous = point;
                lastDistance = distance;
            }
            (_scratch, _polygon) = (_polygon, _scratch);
        }

        private void Paint(Color tint, float opacity)
        {
            if (_polygon.Count < 3 || opacity <= .002f) return;
            tint.a *= Mathf.Clamp01(opacity);
            _painter.fillColor = tint;
            _painter.BeginPath();
            _painter.MoveTo(_polygon[0]);
            for (var i = 1; i < _polygon.Count; i++) _painter.LineTo(_polygon[i]);
            _painter.ClosePath();
            _painter.Fill();
        }
    }
}
