namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// The cutscene's screen overlay: letterbox bars, the dialogue box with a coloured name tag, the
    /// hold-to-skip meter and a full-screen fade. Presentation only; <see cref="CutscenePlayer"/> drives it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CutsceneDialogueView : MonoBehaviour
    {
        // remaining characters stay laid out but invisible, so words don't jump lines as they type out.
        private const string HiddenTag = "<alpha=#00>";

        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning decorations;
        [SerializeField] private CutsceneTuning tuning;
        [SerializeField, Min(1f)] private float imageSize = 32f;
        [SerializeField, Min(0f)] private float imageGap = 8f;

        private VisualElement _dialogue;
        private VisualElement _surface, _backing, _dither, _speakerTag, _note;
        private Color? _speakerAccent;
        private Label _speaker;
        private Label _line;
        private VisualElement _continue;
        private VisualElement _skip;
        private VisualElement _skipFill;
        private VisualElement _skipButtons;
        private VisualElement _fade;
        private CrescendoPanelTransition _transition;
        private string _text = string.Empty;
        private Image _image;
        private string _imagePrefix = string.Empty;

        private void OnEnable() => Bind(GetComponent<UIDocument>().rootVisualElement);

        private void Bind(VisualElement root)
        {
            _dialogue = root.Q("dialogue");
            _speaker = root.Q<Label>("speaker");
            _line = root.Q<Label>("line");
            _continue = root.Q("continue");
            _skip = root.Q("skip");
            _skipFill = root.Q("skip-fill");
            _skipButtons = root.Q("skip-buttons");
            _fade = root.Q("fade");
            if (_dialogue == null || _speaker == null || _line == null || _continue == null || _skip == null
                || _skipFill == null || _fade == null)
            {
                Debug.LogError("CutsceneDialogueView could not find its elements in the UXML.", this);
                enabled = false;
                return;
            }

            if (_image == null)
            {
                _image = new Image { name = "dialogue-image", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                _image.style.position = Position.Absolute;
                _image.style.left = 0f;
                _image.style.top = 0f;
                _image.style.width = imageSize;
                _image.style.height = imageSize;
                _image.style.display = DisplayStyle.None;
                _line.Add(_image);
            }

            _speakerAccent = null;
            if (theme != null && decorations != null && tuning != null)
                ApplyPresentation(root);
            else
                _continue.Add(new Label("Continue") { pickingMode = PickingMode.Ignore });
            _transition = new CrescendoPanelTransition(_dialogue, decorations?.transitions, theme != null ? theme.Coral : Color.clear);
            _transition.Reset(false);
        }

        public void ShowImage(Sprite sprite)
        {
            if (_image == null) return;
            _image.sprite = sprite;
            _image.style.display = sprite != null ? DisplayStyle.Flex : DisplayStyle.None;

            // invisible space at the start of the first line, as wide as the icon plus the gap
            _imagePrefix = sprite != null ? $"<space={imageSize + imageGap}px>" : string.Empty;
        }

        private void ApplyPresentation(VisualElement root)
        {
            var content = root.Q("dialogue-content");
            _surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
            _surface.AddToClassList("dialogue__surface");
            _surface.pickingMode = PickingMode.Ignore;
            _surface.style.paddingLeft = _surface.style.paddingRight = 32f;
            _surface.style.paddingTop = 36f;
            _surface.style.paddingBottom = 22f;
            _dialogue.Add(_surface);
            _surface.Add(content);
            _speaker.RemoveFromHierarchy();

            _note = CrescendoDecorations.FloatingNote(tuning.presentation.continuationNoteSize, theme.Cream, theme.Coral);
            _note.name = "dialogue-next-note";
            _continue.Add(_note);

            CrescendoDecorations.StyleText(_speaker, theme.Heading, theme.BasePlum);
            CrescendoDecorations.StyleText(_line, theme.Body, theme.Cream);
            root.Query<Label>(className: "skip__label").ForEach(label => CrescendoDecorations.StyleText(label, theme.Label, theme.Cream));
            InputPromptGlyphs.RefreshAlternatives(_skipButtons, "E", "A", theme);
            CrescendoDecorations.PaintRibbon(root.Q("skip-track"), theme.BasePlum, theme.Cream, 1.5f, 7f);
            CrescendoDecorations.PaintRibbon(_skipFill, theme.Coral, Color.clear, 0f, 5f);
        }

        private void ApplySpeakerAccent(Color color)
        {
            if (_speakerAccent == color) return;
            _speakerAccent = color;
            if (_surface == null)
            {
                _speaker.style.backgroundColor = color;
                return;
            }

            var accent = Color.Lerp(theme.Coral, color, tuning.presentation.speakerAccentInfluence);
            _backing?.RemoveFromHierarchy();
            _backing = CrescendoDecorations.Backing(decorations.panel, decorations.backing,
                decorations.backingMaterial, accent, edgeScale: 0.55f);
            _dialogue.Insert(0, _backing);
            _dither?.RemoveFromHierarchy();
            _dither = CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial, accent, 0.25f);
            _surface.Insert(0, _dither);

            _speaker.RemoveFromHierarchy();
            _speakerTag?.RemoveFromHierarchy();
            _speakerTag = CrescendoDecorations.Strip(_speaker, decorations.highlight, color);
            _speakerTag.AddToClassList("dialogue__speaker-tag");
            _dialogue.Add(_speakerTag);
        }

        private void LateUpdate()
        {
            if (theme != null) InputPromptGlyphs.RefreshAlternatives(_skipButtons, "E", "A", theme);
            if (_dialogue == null || _dialogue.style.display == DisplayStyle.None) return;
            var time = Time.unscaledTime;
            CrescendoDecorations.UpdateDecorationTime(time);
            if (_note != null && _continue.style.visibility == Visibility.Visible)
            {
                var settings = tuning.presentation;
                var y = Mathf.Sin(time * settings.continuationNoteFrequency * Mathf.PI * 2f) * settings.continuationNoteAmplitude;
                _note.style.translate = new Translate(0f, y);
            }
        }

        internal void ShowPreview(VisualElement root, CrescendoUiTheme uiTheme,
            CrescendoUiPlaygroundTuning uiDecorations, CutsceneTuning cutsceneTuning)
        {
            theme = uiTheme;
            decorations = uiDecorations;
            tuning = cutsceneTuning;
            Bind(root);
            var speaker = tuning.GetSpeaker(CutsceneSpeaker.Mom);
            ShowLine(speaker.Name, speaker.Color, "I've had it with you kids hugging your instruments all day!");
            SetVisibleCharacters(LineLength);
            SetSkipProgress(0.42f);
            SetFade(0f);
        }

        internal void UpdatePreview() => LateUpdate();

        public void ShowLine(string speaker, Color color, string text)
        {
            if (_dialogue == null) return;
            _text = text ?? string.Empty;
            _speaker.text = speaker;
            ApplySpeakerAccent(color);
            _transition.SetVisible(true, decorations?.transitions?.dialogueOpening);
            SetVisibleCharacters(0);
        }

        public void SetVisibleCharacters(int count)
        {
            if (_line == null) return;
            count = Mathf.Clamp(count, 0, _text.Length);
            var typed = count >= _text.Length ? _text : _text.Substring(0, count) + HiddenTag + _text.Substring(count);
            _line.text = _imagePrefix + typed;   // the space sits before the typed text, so typing never cuts it
            _continue.style.visibility = count >= _text.Length ? Visibility.Visible : Visibility.Hidden;
        }

        public int LineLength => _text.Length;

        public void HideLine()
        {
            _transition?.SetVisible(false);
        }

        public void SetSkipProgress(float progress)
        {
            if (_skipFill == null) return;
            _skipFill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);
            _skip.EnableInClassList("skip--holding", progress > 0f);
        }

        public void SetFade(float alpha)
        {
            if (_fade != null) _fade.style.opacity = Mathf.Clamp01(alpha);
        }
    }
}
