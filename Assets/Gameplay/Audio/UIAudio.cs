namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// Main menu sounds
    /// Hover or focus plays navigate and a moving slider plays volume up or down
    /// <see cref="MainMenu"/> calls confirm back and settings so each action plays one sound
    /// Clips live in <see cref="MenuAudioTuning"/>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIAudio : MonoBehaviour
    {
        // menu focusing itself on open or panel switch stays silent
        private const float QuietAfterOpen = 0.35f;
        private const float QuietAfterAction = 0.2f;

        [SerializeField] private MenuAudioTuning tuning;
        [SerializeField] private UIDocument document;

        private sealed class ElementState
        {
            public bool Hovered, Focused;
        }

        private readonly Dictionary<VisualElement, ElementState> _bound = new();
        private float _quietUntil;

        private void Awake()
        {
            if (document == null) document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            _quietUntil = Time.unscaledTime + QuietAfterOpen;
            BindDocument();
        }

        private void Start() => BindDocument();

        private void BindDocument()
        {
            var root = document != null ? document.rootVisualElement : null;
            if (root == null) return;
            root.Query<Button>().ForEach(element => BindNavigation(element));
            root.Query<Slider>().ForEach(BindSlider);
        }

        private void BindNavigation(VisualElement element)
        {
            if (_bound.ContainsKey(element)) return;
            var state = new ElementState();
            _bound[element] = state;
            element.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!state.Hovered && !state.Focused) PlayNavigate();
                state.Hovered = true;
            });
            element.RegisterCallback<PointerLeaveEvent>(_ => state.Hovered = false);
            element.RegisterCallback<FocusInEvent>(_ =>
            {
                if (!state.Focused && !state.Hovered) PlayNavigate();
                state.Focused = true;
            });
            element.RegisterCallback<FocusOutEvent>(_ => state.Focused = false);
        }

        private void BindSlider(Slider slider)
        {
            if (_bound.ContainsKey(slider)) return;
            BindNavigation(slider);
            slider.RegisterValueChangedCallback(evt =>
            {
                if (tuning == null || Mathf.Approximately(evt.newValue, evt.previousValue)) return;
                (evt.newValue > evt.previousValue ? tuning.volumeUp : tuning.volumeDown).Play(tuning.output);
            });
        }

        public void PlayNavigate()
        {
            if (Time.unscaledTime < _quietUntil) return;
            Play(tuning != null ? tuning.navigate : null);
        }

        public void PlayConfirm() => PlayAction(tuning != null ? tuning.confirm : null);
        public void PlayBack() => PlayAction(tuning != null ? tuning.back : null);
        public void PlaySettingsOpen() => PlayAction(tuning != null ? tuning.settingsOpen : null);

        private void PlayAction(SoundCue cue)
        {
            _quietUntil = Mathf.Max(_quietUntil, Time.unscaledTime + QuietAfterAction);
            Play(cue);
        }

        // keep playing while paused so they finish through the scene load after Start
        private void Play(SoundCue cue) => cue?.Play(tuning != null ? tuning.output : null, 1f, ignoreListenerPause: true);

        private void OnDisable() => _bound.Clear();
    }
}
