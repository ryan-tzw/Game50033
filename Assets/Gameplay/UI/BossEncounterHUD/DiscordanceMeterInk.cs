using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Game50033.DiscordanceVisualFeedback;

namespace Game50033
{
    // The interior follows the fill mask. The overprint follows the full, authored ribbon.
    internal sealed class DiscordanceMeterInk : VisualElement
    {
        private const int SprayCapacity = 320;
        private static readonly Color32[] SprayPalette =
        {
            new(0xB7, 0x7A, 0xE3, 255), new(0xE0, 0xB3, 0xF6, 255),
            new(0x7F, 0x45, 0x9F, 255), new(0x4E, 0x2A, 0x76, 255),
            new(0xF2, 0xD8, 0xFF, 255)
        };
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
        private readonly List<SprayParticle> _spray = new(SprayCapacity);
        private readonly System.Random _sprayRandom = new();
        private Vector2 _ribbonShake;
        private float _sprayCarry, _spraySuppression;

        private struct SprayParticle
        {
            internal float EmitX;
            internal Vector2 Offset, Velocity;
            internal float Age, Lifetime, Gravity, Size, Rotation, Spin;
            internal Color Color;
            internal bool Child, Split;
        }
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
            RegisterCallback<DetachFromPanelEvent>(_ => ClearSpray());
            Overprint = new VisualElement { name = "discordance-overprint", pickingMode = PickingMode.Ignore };
            Overprint.style.position = Position.Absolute;
            Overprint.style.left = Overprint.style.right = Overprint.style.top = Overprint.style.bottom = 0f;
            Overprint.generateVisualContent += context => DrawOverprint(context, ribbonSlant, border);
        }

        internal bool Present(int level, float fraction, float pulse, float release, Vector2 ribbonShake,
            IReadOnlyList<RemovedInk> removedInk)
        {
            var visible = level > 0 || release < 1f;
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            Overprint.style.display = level > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _ribbonShake = ribbonShake;
            if (!visible)
            {
                ClearSpray();
                return false;
            }
            _level = level;
            _fraction = fraction;
            _pulse = pulse;
            _removedInk = removedInk;
            _time = Time.time * _tuning.motionSpeed;
            var suppression = Mathf.Lerp(1f, 1f - _tuning.resonanceSuppression, 1f - Ease(release));
            _energy = _tuning.Intensity(level) * suppression;
            _spraySuppression = Mathf.Clamp01(suppression);
            UpdateSpray(level);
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
            }

            DrawSpray();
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

        internal void ClearSpray()
        {
            _spray.Clear();
            _sprayCarry = 0f;
        }

        private void UpdateSpray(int level)
        {
            var heightScale = contentRect.height / 18f;
            if (level <= 0 || _tuning.meterSpray <= 0f || heightScale <= 0f || contentRect.width <= 0f)
            {
                ClearSpray();
                return;
            }

            var dt = Mathf.Min(Time.deltaTime, .05f) * _tuning.motionSpeed;
            if (dt <= 0f) return;
            var rate = level >= 3 ? 86f : level == 2 ? 56f : 36f;
            _sprayCarry += dt * rate * _spraySuppression * _tuning.meterSpray;
            var events = Mathf.Min(32, Mathf.FloorToInt(_sprayCarry));
            _sprayCarry -= Mathf.Floor(_sprayCarry);

            var maxX = Mathf.Max(0f, 468f * _fraction - 8f);
            var offset = _ribbonShake / heightScale + new Vector2(0f, 21f);
            for (var i = 0; i < events; i++)
            {
                var x = RandomRange(0f, maxX);
                AddSprayParticle(x, offset, Vector2.zero, false);
                if (RandomRange(0f, 1f) < .4f)
                    AddSprayParticle(x + 2f, offset, Vector2.zero, false);
            }

            // Iterate backwards so each new child starts at the split point until the next update.
            for (var i = _spray.Count - 1; i >= 0; i--)
            {
                var particle = _spray[i];
                particle.Age += dt;
                if (particle.Age >= particle.Lifetime)
                {
                    _spray[i] = _spray[_spray.Count - 1];
                    _spray.RemoveAt(_spray.Count - 1);
                    continue;
                }

                particle.Velocity.y += particle.Gravity * dt;
                particle.Offset += particle.Velocity * dt;
                particle.Rotation += particle.Spin * dt;
                if (!particle.Child && !particle.Split && particle.Age >= .38f * particle.Lifetime)
                {
                    particle.Split = true;
                    AddSprayParticle(particle.EmitX, particle.Offset, particle.Velocity, true);
                    AddSprayParticle(particle.EmitX, particle.Offset, particle.Velocity, true);
                }
                _spray[i] = particle;
            }
        }

        private void AddSprayParticle(float emitX, Vector2 offset, Vector2 parentVelocity, bool child)
        {
            if (_spray.Count >= SprayCapacity) return;
            _spray.Add(new SprayParticle
            {
                EmitX = emitX,
                Offset = offset,
                Velocity = new Vector2(RandomRange(-18f, 18f) * (child ? 1.2f : .75f) + parentVelocity.x * .45f,
                    RandomRange(23f, 59f) + parentVelocity.y * .55f),
                Gravity = RandomRange(35f, 90f),
                Lifetime = RandomRange(.36f, .8f) * (child ? .68f : 1.05f),
                Size = RandomRange(1.4f, 4f) * (child ? .59f : 1.22f),
                Rotation = RandomRange(0f, Mathf.PI),
                Spin = RandomRange(-5f, 5f),
                Color = SprayPalette[_sprayRandom.Next(SprayPalette.Length)],
                Child = child
            });
        }

        private float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)_sprayRandom.NextDouble());

        private void DrawSpray()
        {
            foreach (var particle in _spray)
            {
                var u = particle.Age / particle.Lifetime;
                var sizeMultiplier = particle.Child ? _tuning.meterFleckFragmentSize : _tuning.meterFleckSize;
                if (sizeMultiplier <= 0f) continue;
                var size = particle.Size * sizeMultiplier * (1f - .62f * u) * (particle.Split ? .53f : 1f) * _scale.y;
                var alpha = Mathf.Clamp01(u / .09f) * Mathf.Pow(1f - u, .48f)
                    * _spraySuppression * (particle.Split ? .72f : 1f);
                // The ancestor already translates with the ribbon. Keep only the shake inherited at emission.
                var centre = new Vector2(particle.EmitX * _scale.x, 0f) + particle.Offset * _scale.y - _ribbonShake;
                var right = size * new Vector2(Mathf.Cos(particle.Rotation), Mathf.Sin(particle.Rotation));
                var down = Vector2.Perpendicular(right);
                Quad(centre - .60f * right - .45f * down, centre + .45f * right - .65f * down,
                    centre + .67f * right + .28f * down, centre - .20f * right + .65f * down);
                Paint(particle.Color, alpha);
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
