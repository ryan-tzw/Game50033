namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.UIElements;

    internal sealed class CrescendoPanelTransition
    {
        private readonly VisualElement _panel;
        private readonly CrescendoTransitionTuning _tuning;
        private readonly IVisualElementScheduledItem _tick;
        private readonly bool _animateBacking;
        private readonly bool _wipeLeftToRight;
        private CrescendoInkFilter _ink;
        private VisualElement _backing;
        private StyleScale _restingBackingScale;
        private Vector3 _baseBackingScale;
        private float _from, _phase, _start, _duration;
        private Action _afterClose;

        internal bool IsOpen { get; private set; }
        internal Color FringeTint { get; set; }

        internal CrescendoPanelTransition(VisualElement panel, CrescendoTransitionTuning tuning, Color fringeTint,
            bool animateBacking = true, bool wipeLeftToRight = false)
        {
            _panel = panel;
            _tuning = tuning;
            _animateBacking = animateBacking;
            _wipeLeftToRight = wipeLeftToRight;
            FringeTint = fringeTint;
            _tick = panel.schedule.Execute(Update).Every(0);
            _tick.Pause();
            panel.RegisterCallback<DetachFromPanelEvent>(_ => Reset(IsOpen));
        }

        internal void Reset(bool visible)
        {
            _afterClose = null;
            IsOpen = visible;
            Finish();
        }

        internal void SetVisible(bool visible, float? opening = null, Action afterClose = null)
        {
            if (visible == IsOpen)
            {
                if (!visible && _ink == null) afterClose?.Invoke();
                return;
            }

            IsOpen = visible;
            _afterClose = afterClose;
            _from = _phase;
            _start = Time.unscaledTime;
            _duration = _tuning == null ? 0f : (visible ? opening ?? _tuning.opening : _tuning.closing)
                * Mathf.Abs((visible ? 1f : 0f) - _from);

            if (_duration <= 0.001f || _panel.panel == null || _tuning.inkMaterial == null)
            {
                Finish();
                return;
            }

            _ink ??= new CrescendoInkFilter(_panel, _tuning, wipeLeftToRight: _wipeLeftToRight);
            _panel.style.display = DisplayStyle.Flex;
            Update();
            _tick.Resume();
        }

        private void Update()
        {
            var time = Mathf.Clamp01((Time.unscaledTime - _start) / _duration);
            if (time >= 1f)
            {
                Finish();
                return;
            }

            _phase = Mathf.Lerp(_from, IsOpen ? 1f : 0f, time);
            var progress = Mathf.Clamp01(_tuning.panelEase.Evaluate(_phase));
            _ink.Progress = progress;
            _ink.FringeTint = FringeTint;
            if (_animateBacking) UpdateBackingScale(progress);
        }

        private void UpdateBackingScale(float progress)
        {
            var backing = _panel.Q(className: "crescendo-panel-backing");
            if (backing != _backing)
            {
                RestoreBackingScale();
                _backing = backing;
                if (_backing != null)
                {
                    _restingBackingScale = _backing.style.scale;
                    _baseBackingScale = _backing.resolvedStyle.scale.value;
                    if (_baseBackingScale == Vector3.zero) _baseBackingScale = Vector3.one;
                }
            }

            if (_backing != null)
            {
                // Both directions use the same reveal phase, including when interrupted mid-bounce.
                var scale = 1f + _tuning.overshoot * _tuning.settle.Evaluate(progress);
                _backing.style.scale = new Scale(_baseBackingScale * scale);
                CrescendoDecorations.SetBackingCutoutScale(_backing, scale);
            }
        }

        private void RestoreBackingScale()
        {
            if (_backing == null) return;
            _backing.style.scale = _restingBackingScale;
            CrescendoDecorations.SetBackingCutoutScale(_backing, 1f);
            _backing = null;
        }

        private void Finish()
        {
            _tick.Pause();
            _phase = IsOpen ? 1f : 0f;
            RestoreBackingScale();
            _panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (_ink != null)
            {
                _ink.Dispose();
                _ink = null;
            }

            var callback = _afterClose;
            _afterClose = null;
            if (!IsOpen) callback?.Invoke();
        }
    }
}
