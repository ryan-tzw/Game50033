namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Serialization;
    using UnityEngine.UIElements;

    internal static class CrescendoDecorations
    {
        private const string CutoutScale = "_CutoutScale";
        private static readonly int DecorationTime = Shader.PropertyToID("_CrescendoUiDecorationTime");

        [Serializable]
        internal sealed class SurfaceStyle
        {
            [Range(0f, 1f)] public float opacity = 0.92f;
            [Min(0f)] public float radius = 32f;
            [Min(0f)] public float horizontalPadding = 18f;
            [Min(0f)] public float verticalPadding = 12f;
            [Min(0f)] public float borderWidth = 2f;
        }

        [Serializable]
        internal sealed class BackingStyle
        {
            [Range(-1f, 1f)] public float shapeVariation;
            public Vector2 offset = new(0f, 5f);
            [Min(0f)] public float protrusion = 25f;
            [Min(0f)] public float distortionStrength = 14f;
            [Min(0.1f)] public float noiseScale = 2.1f;
            [Tooltip("Speed of the backing's animated noise. Zero freezes the morphing shape.")]
            [Min(0f)] public float distortionSpeed = 1.2f;
            [Min(0f)] public float edgeSoftness = 1.05f;
        }

        [Serializable]
        internal sealed class DitherStyle
        {
            [Min(2f)] public float spacing = 6.4f;
            [Tooltip("Maximum dot diameter in UI units. The current spacing limits the rendered diameter so the dots remain separate.")]
            [Min(0.1f)] public float dotDiameter = 5.4f;
            [Tooltip("Minimum diameter in screen pixels. Smaller dots fade instead of shrinking further. Grid spacing limits the footprint.")]
            [Min(0f)] public float minimumDotDiameter = 3f;
            [Range(0f, 1f)] public float opacity = 1f;
            [Tooltip("Controls the opacity fade toward the edge of the corner. 0 disables the fade and 1 fades linearly.")]
            [Min(0f)] public float opacityFalloff = 1f;
            public Vector2 cornerSize = new(123.4f, 98.7f);
            [Tooltip("A value of 1 gives the original study's linear radius falloff.")]
            [Min(0.1f), FormerlySerializedAs("falloffExponent")] public float sizeFalloff = 1f;
            public bool animationEnabled = true;
            [Tooltip("Distance travelled along the noise's time axis per unscaled second. A value of 0 stops the motion.")]
            [Min(0f)] public float evolutionSpeed = 0.34f;
            [Tooltip("Spatial frequency of the simplex noise across the grid. A value of 0 disables the motion.")]
            [Min(0f)] public float spatialFrequency = 1f;
            [Tooltip("Maximum additive change in dot radius, in reference UI units.")]
            [Min(0f)] public float sizeVariation = 0.8f;
        }

        [Serializable]
        internal sealed class StripStyle
        {
            [Min(0f)] public float slant = 10f;
            [Min(0f)] public float softness = 7f;
            [Min(0f)] public float horizontalPadding = 13f;
            [Min(0f)] public float verticalPadding = 2f;
        }

        internal enum MusicalGlyph
        {
            Empty = 0,
            TrebleClef = 0xE050,
            BassClef = 0xE062,
            QuarterNote = 0xE1D5,
            EighthNote = 0xE1D7
        }

        [Serializable]
        internal sealed class StaffStyle
        {
            public Vector2 position;
            public float rotation;
            [Min(0.1f)] public float scale = 1f;
            [Range(0f, 1f)] public float opacity = 0.85f;
            public Color tintMultiplier = Color.white;
            [Tooltip("Distance from the staff's center line to the crest of the wave.")]
            [Min(0f)] public float waveHeight = 14f;
            [Tooltip("Number of wave cycles across the width of the staff.")]
            [Min(0f)] public float waveCycles = 1f;
            [Range(0f, 1f)] public float wavePhase = 0.14f;
            [Tooltip("Optional downward curve at the right end of the staff.")]
            [Min(0f)] public float tailDrop;
            [Range(0f, 0.95f)] public float tailDropStart = 0.73f;
            [Range(1, 8)] public int lineCount = 5;
            [Min(1f)] public float lineSpacing = 7f;
            [Min(0.25f)] public float thickness = 1.35f;
            [Range(0f, 0.45f)] public float endFade = 0.10f;
            [Min(1f)] public float noteSize = 52f;
            [Min(1f)] public float clefSize = 94f;
            public Vector2 clefOverprintOffset = new(3f, 2f);
            public Vector2 noteOverprintOffset = new(2f, 3f);
            public MusicalGlyph[] glyphs = { MusicalGlyph.EighthNote, MusicalGlyph.EighthNote, MusicalGlyph.TrebleClef };
            [Tooltip("Glyph positions from 0 (left) to 1 (right). Missing entries use even spacing.")]
            public float[] glyphPositions;
            [Tooltip("Staff line for each note, numbered from bottom to top. Zero or a missing entry keeps the default placement.")]
            public int[] glyphStaffLines;
        }

        internal static void StyleText(VisualElement element, CrescendoUiTheme.Typography role, Color color)
        {
            if (role.Font != null) element.style.unityFontDefinition = FontDefinition.FromFont(role.Font);
            element.style.unityFontStyleAndWeight = role.Style;
            element.style.color = color;
        }

        internal static VisualElement Surface(SurfaceStyle settings, Color plum, Color outline)
        {
            var surface = new VisualElement();
            surface.AddToClassList("crescendo-panel-surface");
            var style = surface.style;
            style.backgroundColor = Alpha(plum, settings.opacity);
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = outline;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = settings.borderWidth;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = settings.radius;
            style.paddingLeft = style.paddingRight = settings.horizontalPadding;
            style.paddingTop = style.paddingBottom = settings.verticalPadding;
            return surface;
        }

        internal static void UpdateDecorationTime(float seconds) => Shader.SetGlobalFloat(DecorationTime, seconds);

        internal static VisualElement Backing(SurfaceStyle surface, BackingStyle backing, Material material, Color tint,
            float horizontalAllowance = float.PositiveInfinity, int playerSlot = 0, float edgeScale = 1f, float? cornerRadius = null, bool fillInterior = false,
            float edgeDitherWidth = 0f, float motionScale = 1f) =>
            CreateBacking(backing, material, tint, horizontalAllowance, playerSlot, edgeScale,
                cornerRadius ?? surface.radius, fillInterior, edgeDitherWidth, motionScale);

        private static VisualElement CreateBacking(BackingStyle backing, Material material, Color tint,
            float horizontalAllowance, int playerSlot, float edgeScale, float radius, bool fillInterior,
            float edgeDitherWidth, float motionScale, float brushExpansion = 0f)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("crescendo-panel-backing");
            if (material == null) return element;

            var ditherWidth = fillInterior ? Mathf.Max(0f, edgeDitherWidth) : 0f;
            var phase = radius < 0f ? brushExpansion : playerSlot * 6.7f;
            var speedMultiplier = (1f + playerSlot * 0.04f) * motionScale;
            var padding = Vector2.zero;
            var settings = ReadSettings();
            ApplyPadding();
            element.RegisterCallback<GeometryChangedEvent>(evt => ApplyMaterial(evt.newRect.size));

#if UNITY_EDITOR
            // Keep the original element and reveal state intact during in-play Inspector edits.
            element.schedule.Execute(() =>
            {
                var edited = ReadSettings();
                if (edited.Equals(settings)) return;
                settings = edited;
                if (!ApplyPadding()) ApplyMaterial(element.layout.size);
            }).Every(50);
#endif

            return element;

            (Vector4 shape, Vector4 motion, float softness) ReadSettings()
            {
                var offset = backing.offset * edgeScale;
                var protrusion = backing.protrusion * edgeScale;
                var softness = backing.edgeSoftness * edgeScale;
                // Negative protrusion selects solid ink. Negative softness selects halftone coverage.
                return (new Vector4(offset.x, offset.y, fillInterior ? -protrusion : protrusion, backing.shapeVariation),
                    new Vector4(backing.distortionStrength * edgeScale, backing.noiseScale,
                        backing.distortionSpeed * speedMultiplier, ditherWidth > 0f ? -ditherWidth : softness),
                    softness);
            }

            bool ApplyPadding()
            {
                var shape = settings.shape;
                var protrusion = Mathf.Abs(shape.z);
                element.style.visibility = protrusion > 0f ? Visibility.Visible : Visibility.Hidden;
                var vertical = protrusion + new Vector2(shape.x, shape.y).magnitude + settings.motion.x
                    + Mathf.Max(settings.softness, ditherWidth * 0.5f) + brushExpansion + 2f;
                var next = new Vector2(Mathf.Min(vertical, horizontalAllowance), vertical);
                if (next.Equals(padding)) return false;

                padding = next;
                element.style.left = element.style.right = -padding.x;
                element.style.top = element.style.bottom = -padding.y;
                // GeometryChangedEvent updates the material after UI Toolkit has applied the new margins.
                return true;
            }

            void ApplyMaterial(Vector2 elementSize)
            {
                var card = elementSize - 2f * padding;
                if (!(card.x > 0f && card.y > 0f)) return;
                var definition = element.style.unityMaterial.value;
                if (definition.material == null)
                {
                    definition = MaterialDefinition.FromMaterial(material);
                    if (!fillInterior) definition.SetFloat(CutoutScale, 1f);
                    definition.SetFloat("_Phase", phase);
                    definition.SetFloat("_Radius", radius);
                    definition.SetColor("_Tint", Alpha(tint, 1f));
                    element.style.backgroundColor = Color.white;
                }
                definition.SetVector("_Card", new Vector4(card.x, card.y, padding.x, padding.y));
                definition.SetVector("_Shape", settings.shape);
                definition.SetVector("_Motion", settings.motion);
                element.style.unityMaterial = new StyleMaterialDefinition(definition);
            }
        }

        internal static void SetBackingCutoutScale(VisualElement backing, float scale)
        {
            var definition = backing.style.unityMaterial.value;
            if (definition.material == null || definition.GetVector("_Shape").z <= 0f ||
                Mathf.Approximately(definition.GetFloat(CutoutScale), scale)) return;
            definition.SetFloat(CutoutScale, scale);
            backing.style.unityMaterial = new StyleMaterialDefinition(definition);
        }

        internal static VisualElement CornerInk(DitherStyle dither, Material material, Color tint,
            float opacityMultiplier = 1f, bool animate = true, float? opacityOverride = null, float? falloffOverride = null,
            Vector2 ribbonFrame = default)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore, name = "corner-dither" };
            element.AddToClassList("crescendo-panel-motif");
            var opacity = opacityOverride ?? dither.opacity * opacityMultiplier;
            if (material == null || opacity <= 0f || dither.cornerSize.x <= 0f || (ribbonFrame.x <= 0f && dither.cornerSize.y <= 0f))
                return element;
            var animated = animate && dither.animationEnabled && dither.evolutionSpeed > 0f
                && dither.spatialFrequency > 0f && dither.sizeVariation > 0f;
            var support = animated ? Mathf.Pow(1f + 2f * dither.sizeVariation / dither.dotDiameter, 1f / dither.sizeFalloff) : 1f;
            element.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if (size.x <= 0f || size.y <= 0f) return;
                var definition = MaterialDefinition.FromMaterial(material);
                definition.SetVector("_Card", new Vector4(size.x, size.y, dither.cornerSize.x, dither.cornerSize.y));
                definition.SetVector("_Pattern", new Vector4(dither.spacing, dither.dotDiameter, dither.sizeFalloff, support));
                definition.SetVector("_Motion", new Vector4(dither.sizeVariation, dither.spatialFrequency, dither.evolutionSpeed,
                    animated ? 1f : 0f));
                definition.SetVector("_Coverage", new Vector4(falloffOverride ?? dither.opacityFalloff,
                    dither.minimumDotDiameter, ribbonFrame.x, ribbonFrame.y));
                definition.SetColor("_Tint", Alpha(tint, opacity));
                element.style.unityMaterial = new StyleMaterialDefinition(definition);
                element.style.backgroundColor = Color.white;
            });
            return element;
        }

        internal static VisualElement Strip(Label text, StripStyle settings, Color tint, bool trailingStripes = false)
        {
            const float stripeWidth = 5f;
            const float stripeGap = 3.5f;
            var extension = trailingStripes ? 2f * (stripeGap + stripeWidth) : 0f;
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("crescendo-highlight");
            var inset = settings.horizontalPadding + settings.slant * 0.5f;
            element.style.paddingLeft = inset;
            element.style.paddingRight = inset + extension;
            element.style.paddingTop = element.style.paddingBottom = settings.verticalPadding;
            element.generateVisualContent += context =>
            {
                var rect = element.localBound;
                var width = rect.width - extension;
                var height = rect.height;
                if (width <= 0f || height <= 0f) return;
                var slant = Mathf.Clamp(settings.slant, 0f, width * 0.35f);
                var painter = context.painter2D;
                painter.fillColor = tint;
                PaintStrip(painter, 0f, width, height, slant, settings.softness);
                if (!trailingStripes) return;
                var stripeStart = width - slant + stripeGap;
                PaintStrip(painter, stripeStart, stripeWidth + slant, height, slant, settings.softness);
                PaintStrip(painter, stripeStart + stripeWidth + stripeGap, stripeWidth + slant, height, slant, settings.softness);
            };
            element.Add(text);
            return element;
        }

        private static void PaintStrip(Painter2D painter, float left, float width, float height, float slant, float softness)
        {
            painter.BeginPath();
            TraceStrip(painter, new Rect(left, 0f, width, height), slant, softness);
            painter.Fill();
        }

        internal static VisualElement BrushStroke(BackingStyle style, Material material, Color fill,
            Color? outline = null, float outlineWidth = 0f)
        {
            var ink = new VisualElement { pickingMode = PickingMode.Ignore };
            ink.AddToClassList("crescendo-panel-backing");
            if (outline.HasValue && outlineWidth > 0f) ink.Add(Layer(outline.Value, outlineWidth));
            ink.Add(Layer(fill, 0f));
            return ink;

            VisualElement Layer(Color color, float expansion) =>
                CreateBacking(style, material, color, float.PositiveInfinity, 0, 1f,
                    -10f, true, 0f, 1f, expansion);
        }

        internal static VisualElement FloatingNote(float size, Color face, Color overprint)
        {
            var note = new VisualElement { pickingMode = PickingMode.Ignore };
            note.style.width = note.style.height = size;
            note.generateVisualContent += context =>
            {
                var painter = context.painter2D;
                PaintNote(painter, size, new Vector2(2f, 2f), overprint);
                PaintNote(painter, size, Vector2.zero, face);
            };
            return note;
        }

        private static void PaintNote(Painter2D painter, float size, Vector2 offset, Color color)
        {
            Vector2 Point(float x, float y) => offset + new Vector2(x, y) * size;
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(Point(0.43f, 0.64f));
            painter.LineTo(Point(0.55f, 0.12f));
            painter.BezierCurveTo(Point(0.56f, 0.05f), Point(0.61f, 0.03f), Point(0.67f, 0.06f));
            painter.LineTo(Point(0.95f, 0.18f));
            painter.BezierCurveTo(Point(0.98f, 0.20f), Point(0.98f, 0.23f), Point(0.97f, 0.26f));
            painter.LineTo(Point(0.91f, 0.47f));
            painter.LineTo(Point(0.65f, 0.36f));
            painter.LineTo(Point(0.53f, 0.81f));
            painter.BezierCurveTo(Point(0.49f, 0.94f), Point(0.34f, 1f), Point(0.19f, 0.96f));
            painter.BezierCurveTo(Point(0.04f, 0.93f), Point(0.01f, 0.82f), Point(0.08f, 0.73f));
            painter.BezierCurveTo(Point(0.15f, 0.62f), Point(0.31f, 0.60f), Point(0.43f, 0.64f));
            painter.ClosePath();
            painter.Fill();
        }

        internal static void TraceHeart(Painter2D painter, float w, float h, float notchDepth, float taper)
        {
            var center = w * 0.5f;
            var notch = Mathf.Min(notchDepth, h * 0.35f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(center, notch));
            painter.BezierCurveTo(new Vector2(center - w * 0.16f, -notch * 0.5f), new Vector2(0f, -notch * 0.5f), new Vector2(0f, h * 0.32f));
            painter.BezierCurveTo(new Vector2(0f, h * 0.53f), new Vector2(center - w * 0.32f, h * 0.7f), new Vector2(center - w * taper, h * 0.8f));
            painter.LineTo(new Vector2(center, h));
            painter.LineTo(new Vector2(center + w * taper, h * 0.8f));
            painter.BezierCurveTo(new Vector2(center + w * 0.32f, h * 0.7f), new Vector2(w, h * 0.53f), new Vector2(w, h * 0.32f));
            painter.BezierCurveTo(new Vector2(w, -notch * 0.5f), new Vector2(center + w * 0.16f, -notch * 0.5f), new Vector2(center, notch));
            painter.ClosePath();
        }

        internal static void PaintRibbon(VisualElement element, Color fill, Color outline, float border, float slant)
        {
            element.generateVisualContent += context =>
            {
                var rect = context.visualElement.contentRect;
                var inner = new Rect(rect.x + border, rect.y + border, rect.width - 2f * border, rect.height - 2f * border);
                if (inner.width <= 0f || inner.height <= 0f) return;

                var painter = context.painter2D;
                var boundedSlant = Mathf.Min(slant, inner.width * 0.4f);
                painter.fillColor = fill;
                painter.BeginPath();
                TraceStrip(painter, inner, boundedSlant, inner.height * 0.65f);
                painter.Fill();
                if (border <= 0f) return;

                // A filled ring avoids the seam artefact from stroking a closed rounded path.
                painter.fillColor = outline;
                painter.BeginPath();
                TraceStrip(painter, rect, boundedSlant, rect.height * 0.65f);
                TraceStrip(painter, inner, boundedSlant, inner.height * 0.65f);
                painter.Fill(FillRule.OddEven);

            };
        }

        private static void TraceStrip(Painter2D painter, Rect rect, float slant, float softness)
        {
            var topLeft = new Vector2(rect.xMin + slant, rect.yMin);
            var topRight = new Vector2(rect.xMax, rect.yMin);
            var bottomRight = new Vector2(rect.xMax - slant, rect.yMax);
            var bottomLeft = new Vector2(rect.xMin, rect.yMax);
            var round = Mathf.Min(softness, rect.height * 0.48f, rect.width * 0.16f, (rect.width - slant) * 0.45f);
            painter.MoveTo(topLeft + (bottomLeft - topLeft).normalized * round);
            RoundedCorner(painter, topLeft, topRight, round);
            RoundedCorner(painter, topRight, bottomRight, round);
            RoundedCorner(painter, bottomRight, bottomLeft, round);
            RoundedCorner(painter, bottomLeft, topLeft, round);
            painter.ClosePath();
        }

        internal static VisualElement Staff(StaffStyle settings, Font font, Color tint, float width, float height,
            Color? clefOverprint = null, Color? clefOutline = null, float clefOutlineWidth = 0f, Color? noteOverprint = null)
        {
            width = Mathf.Max(1f, width);
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.style.position = Position.Absolute;
            element.style.width = width;
            element.style.height = height;
            element.style.left = settings.position.x;
            element.style.top = settings.position.y;
            element.style.scale = new Scale(Vector2.one * settings.scale);
            element.style.rotate = new Rotate(new Angle(settings.rotation));
            element.style.opacity = settings.opacity;
            tint *= settings.tintMultiplier;
            element.generateVisualContent += context =>
            {
                var drawingWidth = element.contentRect.width;
                if (drawingWidth > 0f) PaintStaff(context, drawingWidth, height, settings, tint);
            };
            if (font == null || settings.glyphs == null) return element;
            for (var index = 0; index < settings.glyphs.Length; index++)
            {
                var glyph = settings.glyphs[index];
                if (glyph == MusicalGlyph.Empty) continue;
                var clef = glyph is MusicalGlyph.TrebleClef or MusicalGlyph.BassClef;
                var position = settings.glyphPositions != null && index < settings.glyphPositions.Length
                    ? Mathf.Clamp01(settings.glyphPositions[index])
                    : (index + 1f) / (settings.glyphs.Length + 1f);
                var y = height * 0.51f + WaveOffset(position, settings, out _);
                var glyphSize = clef ? settings.clefSize : settings.noteSize;
                var overprint = clef ? clefOverprint : noteOverprint;
                var offset = clef ? settings.clefOverprintOffset : settings.noteOverprintOffset;
                var top = y - glyphSize * (clef ? (overprint.HasValue ? 0.72f : 0.50f) : 0.65f);
                var left = -glyphSize * (clef ? 0.247f : 0.193f);
                var staffLine = settings.glyphStaffLines != null && index < settings.glyphStaffLines.Length
                    ? settings.glyphStaffLines[index]
                    : 0;
                if (!clef && staffLine > 0)
                {
                    var lineCount = Mathf.Max(1, settings.lineCount);
                    var lineOffset = ((lineCount + 1) * 0.5f - Mathf.Min(staffLine, lineCount)) * settings.lineSpacing;
                    // anchor Bravura Text’s standalone notes by the head, including the label ascent.
                    left = -glyphSize * 0.133f;
                    top = y + lineOffset - glyphSize * 0.73f;
                }
                if (clef && clefOutline.HasValue && clefOutlineWidth > 0f)
                {
                    var silhouette = MusicGlyph(glyph, font, clefOutline.Value, glyphSize, position, left, top);
                    silhouette.style.unityTextOutlineWidth = clefOutlineWidth;
                    silhouette.style.unityTextOutlineColor = clefOutline.Value;
                    element.Add(silhouette);
                    if (overprint.HasValue)
                    {
                        var offsetSilhouette = MusicGlyph(glyph, font, clefOutline.Value, glyphSize, position,
                            left + offset.x, top + offset.y);
                        offsetSilhouette.style.unityTextOutlineWidth = clefOutlineWidth;
                        offsetSilhouette.style.unityTextOutlineColor = clefOutline.Value;
                        element.Add(offsetSilhouette);
                    }
                }
                if (overprint.HasValue)
                {
                    var shadow = MusicGlyph(glyph, font, overprint.Value, glyphSize, position, left + offset.x, top + offset.y);
                    shadow.name = clef ? "clef-overprint" : "note-overprint";
                    element.Add(shadow);
                }
                element.Add(MusicGlyph(glyph, font, tint, glyphSize, position, left, top));
            }
            return element;
        }

        private static Label MusicGlyph(MusicalGlyph glyph, Font font, Color tint, float size, float position, float left, float top)
        {
            var label = new Label(((char)glyph).ToString()) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("crescendo-music-glyph");
            label.style.unityFontDefinition = FontDefinition.FromFont(font);
            label.style.color = tint;
            label.style.fontSize = size;
            label.style.left = Length.Percent(position * 100f);
            label.style.translate = new Translate(left, 0f);
            label.style.top = top;
            return label;
        }

        private static void PaintStaff(MeshGenerationContext context, float width, float height, StaffStyle settings, Color tint)
        {
            const int segments = 64;
            const int rowVertices = (segments + 1) * 4;
            var lineCount = Mathf.Max(1, settings.lineCount);
            var mesh = context.Allocate(rowVertices * lineCount, segments * 18 * lineCount);
            const float feather = 0.6f;
            var inner = Mathf.Max(0.02f, settings.thickness * 0.5f - feather);
            var outer = settings.thickness * 0.5f + feather;
            for (var line = 0; line < lineCount; line++)
            {
                var y = height * 0.51f + (line - (lineCount - 1) * 0.5f) * settings.lineSpacing;
                for (var point = 0; point <= segments; point++)
                {
                    var time = point / (float)segments;
                    var position = new Vector2(time * width, y + WaveOffset(time, settings, out var slope));
                    var normal = new Vector2(-slope / width, 1f).normalized;
                    var alpha = settings.endFade > 0f
                        ? Mathf.SmoothStep(0f, 1f, Mathf.Min(time, 1f - time) / settings.endFade)
                        : 1f;
                    var ink = Alpha(tint, tint.a * alpha);
                    var clear = Alpha(ink, 0f);
                    WriteVertex(mesh, position - normal * outer, clear);
                    WriteVertex(mesh, position - normal * inner, ink);
                    WriteVertex(mesh, position + normal * inner, ink);
                    WriteVertex(mesh, position + normal * outer, clear);
                }
                for (var point = 0; point < segments; point++)
                {
                    var first = line * rowVertices + point * 4;
                    for (var band = 0; band < 3; band++)
                    {
                        var edge = first + band;
                        WriteQuad(mesh, edge, edge + 4, edge + 5, edge + 1);
                    }
                }
            }
        }

        private static float WaveOffset(float time, StaffStyle settings, out float slope)
        {
            var angle = (time * settings.waveCycles + settings.wavePhase) * (2f * Mathf.PI);
            var tailLength = 1f - Mathf.Clamp(settings.tailDropStart, 0f, 0.95f);
            var tailTime = Mathf.Clamp01((time - (1f - tailLength)) / tailLength);
            slope = settings.waveHeight * (2f * Mathf.PI * settings.waveCycles) * Mathf.Cos(angle)
                + settings.tailDrop * 6f * tailTime * (1f - tailTime) / tailLength;
            return settings.waveHeight * Mathf.Sin(angle) + settings.tailDrop * Mathf.SmoothStep(0f, 1f, tailTime);
        }

        private static void RoundedCorner(Painter2D painter, Vector2 corner, Vector2 next, float round)
        {
            var step = (next - corner).normalized * round;
            painter.QuadraticCurveTo(corner, corner + step);
            painter.LineTo(next - step);
        }

        private static void WriteVertex(MeshWriteData mesh, Vector2 position, Color color) =>
            mesh.SetNextVertex(new Vertex { position = new Vector3(position.x, position.y, Vertex.nearZ), tint = color });

        private static void WriteQuad(MeshWriteData mesh, int a, int b, int c, int d)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)c);
            mesh.SetNextIndex((ushort)d);
        }

        internal static Color Alpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
