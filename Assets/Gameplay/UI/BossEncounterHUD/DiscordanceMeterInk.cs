using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Game50033.DiscordanceVisualFeedback;

namespace Game50033
{
    // The interior follows the fill mask. The overprint follows the full, authored ribbon.
    internal sealed class DiscordanceMeterInk : VisualElement
    {
        private readonly DiscordanceVisualTuning _tuning;
        private readonly float _slant;
        private readonly List<Vector2> _mask = new(24);
        private readonly List<Vector2> _ribbon = new(48);
        private List<Vector2> _polygon = new(48);
        private List<Vector2> _scratch = new(48);
        private List<Vector2> _remainder = new(48);
        private Painter2D _painter;
        private Vector2 _scale;
        private float _width, _height, _time, _energy, _fraction, _pulse;
        private int _level;
        private IReadOnlyList<RemovedInk> _removedInk;
        internal VisualElement Overprint { get; }

        internal readonly struct RemovedInk
        {
            internal readonly float Start, End, Progress;

            internal RemovedInk(float start, float end, float progress)
            {
                Start = start;
                End = end;
                Progress = progress;
            }
        }

        internal DiscordanceMeterInk(DiscordanceVisualTuning tuning, float slant, float ribbonSlant, float border)
        {
            _tuning = tuning;
            _slant = slant;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            generateVisualContent += Draw;
            Overprint = new VisualElement { name = "discordance-overprint", pickingMode = PickingMode.Ignore };
            Overprint.style.position = Position.Absolute;
            Overprint.style.left = Overprint.style.right = Overprint.style.top = Overprint.style.bottom = 0f;
            Overprint.generateVisualContent += context => DrawOverprint(context, ribbonSlant, border);
        }

        internal bool Present(int level, float fraction, float pulse, float release, IReadOnlyList<RemovedInk> removedInk)
        {
            var visible = level > 0 || release < 1f;
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            Overprint.style.display = level > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return false;
            _level = level;
            _fraction = fraction;
            _pulse = pulse;
            _removedInk = removedInk;
            _time = Time.time * _tuning.motionSpeed;
            _energy = _tuning.Intensity(level) * Mathf.Lerp(1f, 1f - _tuning.resonanceSuppression, 1f - Ease(release));
            MarkDirtyRepaint();
            Overprint.MarkDirtyRepaint();
            return true;
        }

        private void Draw(MeshGenerationContext context)
        {
            _painter = context.painter2D;
            _width = contentRect.width;
            _height = contentRect.height;
            if (_width <= 0f || _height <= 0f) return;
            _scale = new Vector2(_width / 468f, _height / 18f);

            foreach (var ink in _removedInk) DrawRemovedInk(in ink);

            if (_fraction <= .001f) return;
            BuildMask(_fraction);
            if (_energy > .001f)
            {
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
        }

        private void DrawRemovedInk(in RemovedInk ink)
        {
            // Restrict the breakup to the part of the old fill that is still exposed.
            var edge = Mathf.Max(_fraction, ink.End);
            if (edge >= ink.Start) return;
            BuildMask(ink.Start);
            var x = _width * edge;
            var slant = Mathf.Min(_slant, x * .4f);
            var opacity = 1f - Ease(ink.Progress);
            var right = _width * ink.Start;
            for (var i = 0; i < 6; i++)
            {
                var top = (i + .12f + .28f * Hash(i)) * _height / 6f;
                var height = _height / 6f * opacity;
                var tip = right - (right - x + slant) * ink.Progress * Hash(i + 9f);
                if (tip <= x - slant) continue;
                Quad(new Vector2(x - slant, top), new Vector2(tip, top + height * .4f),
                    new Vector2(tip - height, top + height), new Vector2(x - slant, top + height));
                Clip(new Vector2(x, 0f), new Vector2(x - slant, _height), keepRight: true);
                var purple = i % 2 == 0 ? _tuning.brightInk : _tuning.lilacInk;
                var heat = 1f - Ease(ink.Progress * (1.5f + Hash(i + 6f)));
                PaintClipped(Color.Lerp(purple, _tuning.resonanceGold, heat), opacity * .83f);
            }

            var flare = _tuning.meterFlareWidth * opacity;
            var strength = opacity * _tuning.meterImpactIntensity;
            if (flare <= 0f || strength <= 0f) return;
            for (var i = 3; i >= 1; i--)
            {
                var width = flare * i / 3f;
                // The clipped glow hugs the retracting edge and exposes the fragmented ink behind it.
                Quad(new Vector2(x - width * .15f, 0f), new Vector2(x + width, 0f),
                    new Vector2(x - slant + width, _height), new Vector2(x - slant - width * .15f, _height));
                PaintClipped(i == 1 ? _tuning.sweepInk : _tuning.resonanceGold, strength * (.52f / i));
            }
        }

        private void DrawOverprint(MeshGenerationContext context, float slant, float border)
        {
            var rect = context.visualElement.contentRect;
            if (rect.width <= 2f * border || rect.height <= 0f || _energy <= .001f) return;
            var phase = .5f + .5f * Mathf.Sin(_time * 19f);
            var kick = (1f - Ease(_pulse)) * _tuning.thresholdPulseStrength;
            var shift = ((.6f + (_level >= 3 ? 1.1f : 0f)) * _energy * phase + kick * 1.8f)
                * _tuning.meterOverprintOffset * (rect.height / 26f);
            if (shift <= .01f) return;

            _painter = context.painter2D;
            BuildRibbon(_ribbon, rect.width, rect.height, Mathf.Min(slant, (rect.width - 2f * border) * .4f), 8);
            _polygon.Clear();
            var offset = rect.position + new Vector2(shift * 2f, shift);
            foreach (var point in _ribbon) _polygon.Add(point + offset);

            // Partition the translated convex shape into disjoint pieces outside the original.
            var opacity = Mathf.Min(.8f, _energy * .65f + kick * .18f);
            for (var i = 0; i < _ribbon.Count && _polygon.Count > 2; i++)
            {
                var a = _ribbon[i] + rect.position;
                var b = _ribbon[(i + 1) % _ribbon.Count] + rect.position;
                if ((b - a).sqrMagnitude < .0001f) continue;
                PaintOutsideEdge(a, b, opacity);
            }
        }

        private void PaintOutsideEdge(Vector2 a, Vector2 b, float opacity)
        {
            // Both halves are computed from the same polygon before reusing the clipping buffers.
            _remainder.Clear();
            _remainder.AddRange(_polygon);
            Clip(a, b, keepRight: true);
            Paint(_tuning.brightInk, opacity);
            (_remainder, _polygon) = (_polygon, _remainder);
            Clip(a, b);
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
            var stagePower = _level >= 3 ? 1.32f : _level == 2 ? .98f : .65f;
            var nominal = _level >= 3 ? 1.42f : _level == 2 ? .95f : .45f;
            var power = Mathf.Min(1.65f, _energy / nominal * _tuning.meterSpray
                + (1f - Ease(_pulse)) * .32f * _tuning.thresholdPulseStrength) * stagePower;
            var phase = _time * (1.6f + (_level >= 2 ? .6f : 0f) + (_level >= 3 ? .75f : 0f));
            var beat = Mathf.Pow(.5f + .5f * Mathf.Sin(phase * 2f * Mathf.PI), 5f);
            for (var j = 0; j < 29; j++)
            {
                var id = j + 3f;
                var clock = _time * (.78f + Hash(id + 4f) * .60f) + Hash(id + 8f);
                var cycle = Mathf.Floor(clock);
                var life = clock - cycle;
                var seed = id + cycle * 41f;
                if (Hash(id + 19f) > Mathf.Min(1f, power * .65f)) continue;
                var direction = Hash(seed + 5f) > .2f ? 1f : -1f;
                var length = (13f + Hash(seed + 2f) * 20f) * power * _tuning.shardSize;
                var travel = (12f + Hash(seed + 3f) * 22f) * power * life;
                var start = Hash(seed + 11f) * Mathf.Max(0f, 468f * _fraction - 8f);
                var y = 21f + travel * .82f + beat * 4f * power;
                var a = new Vector2(start * _scale.x + direction * travel * .85f * _scale.y, y * _scale.y);
                var b = a + new Vector2(direction * length * (1f - life * .43f), length * .90f) * _scale.y;
                var alpha = Ease(life / .065f) * Ease((1f - life) / .32f) * Mathf.Min(1f, power * 1.65f);
                var width = (3.1f + Hash(seed + 9f) * 3.4f) * power * _scale.y * _tuning.shardSize;
                _tuning.ShardColors(j, out var fill, out var backing);
                DrawShard(width * 1.18f, backing, alpha * .8f);
                DrawShard(width, fill, alpha);

                void DrawShard(float halfWidth, Color tint, float opacity)
                {
                    if (halfWidth <= 0f || opacity <= .002f) return;
                    var axis = b - a;
                    var side = Vector2.Perpendicular(axis).normalized * halfWidth;
                    Quad(a, a + axis * .28f + side, b, a + axis * .60f - side * .55f);
                    Clip(new Vector2(0f, _height), new Vector2(_width, _height));
                    Paint(tint, opacity);
                }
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
            var width = _width * fraction;
            BuildRibbon(_mask, width, _height, Mathf.Min(_slant, width * .4f), 4);
        }

        // Match CrescendoDecorations.PaintRibbon's rounded, slanted outline.
        private static void BuildRibbon(List<Vector2> points, float width, float height, float slant, int segments)
        {
            var round = Mathf.Min(height * .48f, Mathf.Min(width * .16f, (width - slant) * .45f));
            var a = new Vector2(slant, 0f);
            var b = new Vector2(width, 0f);
            var c = new Vector2(width - slant, height);
            var d = new Vector2(0f, height);
            points.Clear();
            Corner(d, a, b);
            Corner(a, b, c);
            Corner(b, c, d);
            Corner(c, d, a);

            void Corner(Vector2 previous, Vector2 corner, Vector2 next)
            {
                var from = corner + (previous - corner).normalized * round;
                var to = corner + (next - corner).normalized * round;
                for (var i = 0; i <= segments; i++)
                {
                    var t = i / (float)segments;
                    points.Add(Vector2.Lerp(Vector2.Lerp(from, corner, t), Vector2.Lerp(corner, to, t), t));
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
