namespace Game50033
{
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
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
        internal CrescendoUiPlaygroundTuning Decorations => decorations;
        private string _text = string.Empty;
        private static readonly Regex SpriteTag = new Regex("<sprite [^>]+>|<sprite=[^>]+>");
        private readonly List<int> _visibleOffsets = new();
        internal string VisibleText { get; private set; } = string.Empty;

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

            _speakerAccent = null;
            if (theme != null && decorations != null && tuning != null)
                ApplyPresentation(root);
            else
                _continue.Add(new Label("Continue") { pickingMode = PickingMode.Ignore });
            _transition = new CrescendoPanelTransition(_dialogue, decorations?.transitions, theme != null ? theme.Coral : Color.clear);
            _transition.Reset(false);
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
            PrepareText(text ?? string.Empty);
            _speaker.text = speaker;
            ApplySpeakerAccent(color);
            _transition.SetVisible(true, decorations?.transitions?.dialogueOpening);
            SetVisibleCharacters(0);
        }

        private void PrepareText(string text)
        {
            _text = text;
            _visibleOffsets.Clear();
            if (!SpriteTag.IsMatch(text))
            {
                VisibleText = text;
                return;
            }

            var visible = new StringBuilder(text.Length);
            var index = 0;
            foreach (Match tag in SpriteTag.Matches(text))
            {
                while (index < tag.Index)
                {
                    _visibleOffsets.Add(index);
                    visible.Append(text[index++]);
                }
                _visibleOffsets.Add(index);
                visible.Append('\uFFFC');
                index += tag.Length;
            }
            while (index < text.Length)
            {
                _visibleOffsets.Add(index);
                visible.Append(text[index++]);
            }
            VisibleText = visible.ToString();
        }

        internal void ReplaceLineText(string text) => PrepareText(text);

        public void SetVisibleCharacters(int count)
        {
            if (_line == null) return;
            count = Mathf.Clamp(count, 0, LineLength);
            if (count == LineLength)
                _line.text = _text;
            else
            {
                var offset = _visibleOffsets.Count == 0 ? count : _visibleOffsets[count];
                var hidden = _text.Substring(offset);
                // Sprite alpha is independent of text alpha. Retain its quad and metrics while hidden.
                if (_visibleOffsets.Count != 0)
                    hidden = SpriteTag.Replace(hidden, tag => tag.Value.Insert(tag.Length - 1, " color=#FFFFFF00"));
                _line.text = _text.Substring(0, offset) + HiddenTag + hidden;
            }
            _continue.style.visibility = count == LineLength ? Visibility.Visible : Visibility.Hidden;
        }

        public int LineLength => VisibleText.Length;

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
