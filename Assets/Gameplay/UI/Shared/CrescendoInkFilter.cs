namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>Masks a live UI Toolkit subtree, including its text and custom artwork.</summary>
    internal sealed class CrescendoInkFilter : IDisposable
    {
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Dots = Shader.PropertyToID("_Dots");
        private static readonly int Wipe = Shader.PropertyToID("_Wipe");
        private static readonly int Fringe = Shader.PropertyToID("_Fringe");
        private static readonly int PixelsPerPoint = Shader.PropertyToID("_PixelsPerPoint");

        private readonly VisualElement _element;
        private readonly CrescendoTransitionTuning _tuning;
        private readonly FilterFunctionDefinition _definition;
        private readonly StyleList<FilterFunction> _original;
        private readonly bool _scene;
        private readonly bool _wipeLeftToRight;
        internal bool ReverseDirection { get; set; }
        internal float Progress { get; set; }
        internal Color FringeTint { get; set; }

        internal CrescendoInkFilter(VisualElement element, CrescendoTransitionTuning tuning, bool scene = false,
            bool wipeLeftToRight = false)
        {
            _element = element;
            _tuning = tuning;
            _scene = scene;
            _wipeLeftToRight = wipeLeftToRight;
            _original = element.style.filter;
            _definition = ScriptableObject.CreateInstance<FilterFunctionDefinition>();
            _definition.hideFlags = HideFlags.HideAndDontSave;
            _definition.parameters = Array.Empty<FilterParameterDeclaration>();
            _definition.passes = new[]
            {
                new PostProcessingPass
                {
                    material = tuning.inkMaterial,
                    applySettingsCallback = Apply
                }
            };
            element.style.filter = new StyleList<FilterFunction>(new List<FilterFunction> { new(_definition) });
        }

        private void Apply(MaterialPropertyBlock block, FilterPassContext context)
        {
            var origin = _tuning.origin;
            var direction = _tuning.wipeDirection;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            if (ReverseDirection) direction = -direction;
            block.SetVector(Shape, new Vector4(origin.x, origin.y,
                _tuning.noiseScale, _tuning.noiseAmplitude));
            block.SetVector(Dots, _scene
                ? new Vector4(_tuning.sceneDotSpacing, _tuning.sceneDotRadius, 0f, _tuning.spatialDelay)
                : new Vector4(_tuning.edgeDotSpacing, _tuning.edgeDotRadius, _tuning.edgeWidth, 0f));
            block.SetVector(Wipe, new Vector4(direction.x, direction.y, _scene ? 1f : _wipeLeftToRight ? -1f : 0f, Progress));
            if (!_scene)
            {
                var tint = FringeTint;
                // SetVector passes RGB through unchanged. Match the pass output colour space.
                var ink = QualitySettings.activeColorSpace == ColorSpace.Linear && !context.writesGamma
                    ? tint.linear : tint;
                block.SetVector(Fringe, new Vector4(ink.r, ink.g, ink.b, tint.a * _tuning.edgeOutlineWidth));
            }
            block.SetFloat(PixelsPerPoint, context.scaledPixelsPerPoint);
        }

        public void Dispose()
        {
            _element.style.filter = _original;
            UnityEngine.Object.Destroy(_definition);
        }
    }
}
