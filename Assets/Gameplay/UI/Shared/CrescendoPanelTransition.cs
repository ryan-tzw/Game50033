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
        private CrescendoInkFilter _ink;
        private VisualElement _backing;
        private StyleScale _restingBackingScale;
        private Vector3 _baseBackingScale;
        private VisualElement _front;
        private CrescendoInkFilter _frontInk;
        private float _from, _progress, _start, _duration, _scaleFrom, _appliedScale = 1f;
        private Action _afterClose;

        internal bool IsOpen { get; private set; }

        internal CrescendoPanelTransition(VisualElement panel, CrescendoTransitionTuning tuning, bool animateBacking = true)
        {
            _panel = panel;
            _tuning = tuning;
            _animateBacking = animateBacking;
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
            _from = _progress;
            _scaleFrom = visible && _from == 0f && _tuning != null ? OpeningScale(0f) : _appliedScale;
            _start = Time.unscaledTime;
            _duration = _tuning == null ? 0f : (visible ? opening ?? _tuning.opening : _tuning.closing)
                * Mathf.Abs((visible ? 1f : 0f) - _from);

            if (_duration <= 0.001f || _panel.panel == null || _tuning.inkMaterial == null)
            {
                Finish();
                return;
            }

            _ink ??= new CrescendoInkFilter(_panel, _tuning);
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

            _progress = Mathf.Lerp(_from, IsOpen ? 1f : 0f, _tuning.panelEase.Evaluate(time));
            _ink.Progress = _progress;
            UpdateForeground();
            if (_animateBacking) UpdateBackingScale(time);
        }

        private float OpeningScale(float time) => 1f + _tuning.overshoot * _tuning.settle.Evaluate(time);

        private void UpdateBackingScale(float time)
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

            var settle = Mathf.SmoothStep(0f, 1f, time);
            // Blend out any difference between the current scale and the curve when reopening mid-close.
            _appliedScale = IsOpen
                ? OpeningScale(Mathf.Lerp(_from, 1f, time)) + (_scaleFrom - OpeningScale(_from)) * (1f - settle)
                : Mathf.Lerp(_scaleFrom, 1f, settle);
            if (_backing != null) _backing.style.scale = new Scale(_baseBackingScale * _appliedScale);
        }

        private void RestoreBackingScale()
        {
            if (_backing == null) return;
            _backing.style.scale = _restingBackingScale;
            _backing = null;
        }

        private void UpdateForeground()
        {
            if (_tuning.backingLead <= 0f) return;
            var front = _panel.Q(className: "crescendo-panel-surface");
            if (front != _front)
            {
                _frontInk?.Dispose();
                _front = front;
                _frontInk = front == null ? null : new CrescendoInkFilter(front, _tuning);
            }
            if (_frontInk == null) return;
            _ink.Progress = Mathf.Clamp01(_progress / (1f - _tuning.backingLead));
            _frontInk.Progress = _progress;
        }

        private void Finish()
        {
            _tick.Pause();
            _progress = IsOpen ? 1f : 0f;
            _appliedScale = 1f;
            RestoreBackingScale();
            _panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            _frontInk?.Dispose();
            _frontInk = null;
            _front = null;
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
