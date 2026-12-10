namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Events;
    using UnityEngine.InputSystem;
    using UnityEngine.UIElements;

    [DisallowMultipleComponent]
    public sealed class TutorialDialoguePlayer : MonoBehaviour
    {
        [SerializeField] private CutsceneDialogueView view;
        [SerializeField] private CutsceneTuning tuning;
        [SerializeField] private DialogueScript script;
        [SerializeField] private LobbyTuning lobbyTuning;
        [SerializeField] private CrescendoUiTheme theme;
        [Tooltip("Lines played by Play() with no arguments. Tutorial steps pass their own lines instead.")]
        [SerializeField] private string[] lineIds = Array.Empty<string>();
        [Tooltip("Plays each speaker's voice blips while their text types out. Optional.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Raised each time a set of lines finishes.")]
        [SerializeField] private UnityEvent finished = new();

        public UnityEvent Finished => finished;
        public bool IsPlaying { get; private set; }

        private enum Navigation { None, Back, Next }

        private VisualElement _dialogue, _navigationRow, _hudRow;
        private NavigationControl _back, _next;
        private GameManager _gameManager;

        private string[] _playing = Array.Empty<string>();   // the lines currently being played
        private int _line;
        private string[] _pages = Array.Empty<string>();
        private int _page;
        private PromptControllers _promptControllers;
        private float _shownCharacters;
        private int _shownFrame;
        private bool _voteOpen;
        private string _speakerName;
        private Color _speakerColor;
        private CutsceneTuning.SpeakerStyle _speakerStyle;
        private int _lettersSinceBlip;
        private float _nextBlipAt;
        private int _lastTutorialClip = -1;

        private void Awake()
        {
            if (!view || !view.TryGetComponent(out UIDocument document)) return;
            // The cutscene document starts with a black overlay. Mount it only when the lobby runs.
            document.enabled = true;
            view.enabled = true;
        }

        private void Start()
        {
            if (view == null) return;
            if (!IsPlaying) view.HideLine();
            view.SetSkipProgress(0f);
            view.SetFade(0f);

            var root = view.GetComponent<UIDocument>()?.rootVisualElement;
            foreach (var name in new[] { "skip", "bar-top", "bar-bottom" })
            {
                var element = root?.Q(name);
                if (element != null) element.style.display = DisplayStyle.None;
            }
        }

        public void Play() => Play(lineIds);

        public void Play(string[] ids) => Play(ids, FindFirstObjectByType<GameManager>());

        internal void Play(string[] ids, GameManager gameManager)
        {
            if (IsPlaying) return;
            if (ids == null || ids.Length == 0)
            {
                finished.Invoke();
                return;
            }

            if (!isActiveAndEnabled || !view || !view.isActiveAndEnabled || !tuning || !script || !gameManager)
            {
                Debug.LogError($"Tutorial dialogue could not start (player active: {isActiveAndEnabled}, view active: {view && view.isActiveAndEnabled}, tuning: {(bool)tuning}, script: {(bool)script}, game manager: {(bool)gameManager}).", this);
                return;
            }

            try
            {
                BindNavigation();
                _back.ClearFeedback();
                _next.ClearFeedback();
                _gameManager = gameManager;
                _playing = ids;
                ShowLine(0);
                IsPlaying = true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                Stop();
            }
        }

        // Read after the game manager and the vote prompt have handled their inputs.
        private void LateUpdate()
        {
            _back?.UpdateFeedback();
            _next?.UpdateFeedback();
            if (!IsPlaying || _voteOpen) return;

            var controllers = InputPromptGlyphs.PresentControllers;
            if (controllers != _promptControllers)
            {
                _promptControllers = controllers;
                _back.RefreshPrompts(controllers);
                _next.RefreshPrompts(controllers);
                bool revealed = _shownCharacters >= view.LineLength;
                view.ReplaceLineText(InputPromptGlyphs.ExpandInline(_pages[_page], controllers));
                _shownCharacters = revealed ? view.LineLength : Mathf.Min(_shownCharacters, view.LineLength);
                view.SetVisibleCharacters(Mathf.FloorToInt(_shownCharacters));
            }
            PositionAboveHud();
            if (Time.frameCount > _shownFrame && TryReadNavigation(out var direction, out var player))
            {
                if (direction == Navigation.Back)
                {
                    _next.ClearFeedback();
                    _back.ShowFeedback(player);
                    if (_page > 0) ShowPage(_page - 1);
                    else ShowLine(_line - 1, lastPage: true);
                    RevealPage();
                }
                else
                {
                    _back.ClearFeedback();
                    _next.ShowFeedback(player);
                    if (_shownCharacters < view.LineLength) RevealPage();
                    else if (_page + 1 < _pages.Length) ShowPage(_page + 1);
                    else if (_line + 1 < _playing.Length) ShowLine(_line + 1);
                    else Finish();
                }
                return;
            }

            if (_shownCharacters >= view.LineLength) return;
            var before = Mathf.FloorToInt(_shownCharacters);
            _shownCharacters = Mathf.Min(view.LineLength, _shownCharacters + tuning.dialogue.charactersPerSecond * Time.unscaledDeltaTime);
            var after = Mathf.FloorToInt(_shownCharacters);
            view.SetVisibleCharacters(after);
            Babble(before, after);
        }

        private bool CanGoBack => _line > 0 || _page > 0;

        // Consume at most one eligible press per frame, in session roster order.
        private bool TryReadNavigation(out Navigation direction, out Player source)
        {
            foreach (var player in _gameManager.Players)
            {
                if (!player || !player.TryGetComponent(out PlayerInput input) || !TutorialCombatTracker.IsConnected(input))
                    continue;
                foreach (var device in input.devices)
                {
                    direction = ReadNavigation(device);
                    if (direction == Navigation.None) continue;
                    source = player;
                    return true;
                }
            }

            direction = Navigation.None;
            source = null;
            return false;
        }

        private Navigation ReadNavigation(InputDevice device)
        {
            switch (device)
            {
                case Keyboard keyboard:
                    if (CanGoBack && keyboard.qKey.wasPressedThisFrame) return Navigation.Back;
                    if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame
                        || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                        return Navigation.Next;
                    break;
                case Gamepad pad:
                    if (CanGoBack && pad.buttonEast.wasPressedThisFrame) return Navigation.Back;
                    if (pad.buttonSouth.wasPressedThisFrame) return Navigation.Next;
                    break;
                case Mouse mouse when mouse.leftButton.wasPressedThisFrame && _navigationRow.panel != null:
                    var position = mouse.position.ReadValue();
                    position.y = Screen.height - position.y;
                    var point = RuntimePanelUtils.ScreenToPanel(_navigationRow.panel, position);
                    if (CanGoBack && _back.Button.worldBound.Contains(point)) return Navigation.Back;
                    if (_next.Button.worldBound.Contains(point)) return Navigation.Next;
                    break;
            }
            return Navigation.None;
        }

        private void BindNavigation()
        {
            var root = view.GetComponent<UIDocument>()?.rootVisualElement;
            var dialogue = root?.Q("dialogue");
            var content = dialogue?.Q("dialogue-content");
            var line = content?.Q<Label>("line");
            var continuation = content?.Q("continue");
            if (content?.parent == null || line == null || continuation == null)
                throw new InvalidOperationException("Tutorial dialogue is missing its panel, content, line or continuation element.");

            _dialogue = dialogue;
            if (_navigationRow?.parent != content.parent || _back == null || _next == null)
            {
                _navigationRow?.RemoveFromHierarchy();
                continuation.style.display = DisplayStyle.None;
                content.style.flexShrink = 0f;
                line.style.flexShrink = 0f;

                // To keep footer in the surface's layout, below the full height of the wrapped text.
                _navigationRow = new VisualElement { name = "tutorial-navigation", pickingMode = PickingMode.Ignore };
                _navigationRow.style.alignSelf = Align.Stretch;
                _navigationRow.style.flexDirection = FlexDirection.Row;
                _navigationRow.style.flexShrink = 0f;
                _navigationRow.style.justifyContent = Justify.SpaceBetween;
                _navigationRow.style.alignItems = Align.Center;
                _navigationRow.style.marginTop = 8f;
                _navigationRow.style.paddingTop = 8f;
                if (theme != null)
                {
                    _navigationRow.style.borderTopWidth = 1f;
                    _navigationRow.style.borderTopColor = CrescendoDecorations.Alpha(theme.Cream, 0.2f);
                }
                content.parent.Add(_navigationRow);
                _back = new NavigationControl(_navigationRow, "Back", "Q", "B", theme, view.Decorations, portraitAfter: true);
                _next = new NavigationControl(_navigationRow, "Next", "E", "A", theme, view.Decorations, portraitAfter: false);
            }

            var hud = FindFirstObjectByType<GameplayHUD>();
            _hudRow = hud ? hud.GetComponent<UIDocument>()?.rootVisualElement?.Q("players") : null;
            PositionAboveHud();
        }

        private void PositionAboveHud()
        {
            const float minimumBottom = 148f;
            const float hudGap = 24f;
            var bottom = minimumBottom;
            if (_hudRow?.parent != null && _hudRow.worldBound.height > 0f)
            {
                var hudBounds = _hudRow.parent.worldBound;
                var dialogueHeight = _dialogue.parent.worldBound.height;
                if (hudBounds.height > 0f && dialogueHeight > 0f)
                {
                    var hudTopFromBottom = hudBounds.yMax - _hudRow.worldBound.yMin;
                    bottom = Mathf.Max(bottom, hudTopFromBottom / hudBounds.height * dialogueHeight + hudGap);
                }
            }
            if (_dialogue.style.bottom.value.value != bottom) _dialogue.style.bottom = bottom;
        }

        private void ShowLine(int index, bool lastPage = false)
        {
            _line = index;
            var id = _playing[index];

            if (!script.TryGetLine(id, out var line))
            {
                Debug.LogWarning($"Dialogue line '{id}' is not in {script.name}.", this);
                _speakerStyle = null;
                _speakerName = "?";
                _speakerColor = Color.white;
                _pages = new[] { $"[missing line: {id}]" };
                ShowPage(0);
                return;
            }

            var tutorialSpeaker = lobbyTuning ? lobbyTuning.tutorialSpeaker : null;
            var style = tutorialSpeaker != null && tutorialSpeaker.speaker == line.speaker
                ? tutorialSpeaker : tuning.GetSpeaker(line.speaker);
            _speakerStyle = style;
            _speakerName = style != null ? style.Name : line.speaker.ToString();
            _speakerColor = style != null ? style.Color : Color.white;
            _pages = line.Pages;
            ShowPage(lastPage ? _pages.Length - 1 : 0);
        }

        private void ShowPage(int page)
        {
            _page = page;
            _shownFrame = Time.frameCount;
            _shownCharacters = 0f;
            _lettersSinceBlip = Mathf.Max(0, (_speakerStyle?.charactersPerBlip ?? 1) - 1);
            _back.Button.SetEnabled(CanGoBack);
            _back.Button.style.opacity = CanGoBack ? 1f : 0.42f;
            _promptControllers = InputPromptGlyphs.PresentControllers;
            _back.RefreshPrompts(_promptControllers);
            _next.RefreshPrompts(_promptControllers);
            var text = InputPromptGlyphs.ExpandInline(_pages[page], _promptControllers);
            view.ShowLine(_speakerName, _speakerColor, text);
        }

        private void RevealPage()
        {
            _shownCharacters = view.LineLength;
            view.SetVisibleCharacters(view.LineLength);
        }

        private void Babble(int fromCharacter, int toCharacter)
        {
            var style = _speakerStyle;
            if (!voiceSource || style == null) return;
            var clips = lobbyTuning && style == lobbyTuning.tutorialSpeaker ? lobbyTuning.tutorialVoiceClips : null;
            if (!style.voice && (clips == null || clips.Length == 0)) return;

            var text = view.VisibleText;
            for (var i = fromCharacter; i < toCharacter && i < text.Length; i++)
            {
                if (!char.IsLetterOrDigit(text[i])) continue;
                _lettersSinceBlip++;
                if (_lettersSinceBlip < style.charactersPerBlip || Time.unscaledTime < _nextBlipAt
                    || voiceSource.isPlaying) continue;

                var clip = style.voice;
                if (clips != null && clips.Length > 0)
                {
                    var hasPrevious = _lastTutorialClip >= 0 && _lastTutorialClip < clips.Length && clips.Length > 1;
                    var index = UnityEngine.Random.Range(0, clips.Length - (hasPrevious ? 1 : 0));
                    if (hasPrevious && index >= _lastTutorialClip) index++;
                    _lastTutorialClip = index;
                    if (clips[index]) clip = clips[index];
                }

                if (!clip) break;
                _lettersSinceBlip = 0;
                _nextBlipAt = Time.unscaledTime + (lobbyTuning ? lobbyTuning.tutorialVoiceInterval : 0.11f);
                voiceSource.pitch = UnityEngine.Random.Range(style.voicePitch.x, style.voicePitch.y);
                voiceSource.PlayOneShot(clip, style.voiceVolume);
                break;
            }
        }

        internal void SetVoteOpen(bool open)
        {
            _voteOpen = open;
            _shownFrame = Time.frameCount;
            if (!open) return;
            _back?.ClearFeedback();
            _next?.ClearFeedback();
            if (voiceSource) voiceSource.Stop();
        }

        internal void Stop()
        {
            if (IsPlaying)
            {
                _back?.ClearFeedback();
                _next?.ClearFeedback();
            }
            IsPlaying = false;
            _voteOpen = false;
            if (voiceSource) voiceSource.Stop();
            if (view) view.HideLine();
        }

        private void Finish()
        {
            _back.ClearFeedback();
            _next.ClearFeedback();
            IsPlaying = false;
            view.HideLine();
            finished.Invoke();
        }

        private sealed class NavigationControl
        {
            private const float FeedbackDuration = 0.68f;
            private const float PortraitSize = 48f;
            private readonly Image _portrait;
            private readonly Color _surfaceColor;
            private readonly CrescendoUiPlaygroundTuning _decorations;
            private readonly VisualElement _prompts;
            private VisualElement _highlight;
            private readonly string _key, _face;
            private readonly CrescendoUiTheme _theme;
            private float _pressedAt = float.NegativeInfinity;
            private Color _instrumentColor;

            internal Button Button { get; }

            internal NavigationControl(VisualElement row, string caption, string key, string face,
                CrescendoUiTheme theme, CrescendoUiPlaygroundTuning decorations, bool portraitAfter)
            {
                var group = new VisualElement { pickingMode = PickingMode.Ignore };
                group.style.flexDirection = FlexDirection.Row;
                group.style.alignItems = Align.Center;
                row.Add(group);

                _surfaceColor = theme != null ? theme.BasePlum : new Color32(28, 23, 34, 255);
                _decorations = decorations;
                _theme = theme;
                _key = key;
                _face = face;

                Button = new Button { name = "tutorial-" + caption.ToLowerInvariant(), focusable = false };
                Button.style.flexDirection = FlexDirection.Row;
                Button.style.minWidth = 120f;
                Button.style.height = 40f;
                Button.style.marginLeft = Button.style.marginRight = 0f;
                Button.style.marginTop = Button.style.marginBottom = 0f;
                Button.style.borderTopWidth = Button.style.borderBottomWidth =
                    Button.style.borderLeftWidth = Button.style.borderRightWidth = 0f;
                Button.style.backgroundColor = Color.clear;
                Button.style.backgroundImage = StyleKeyword.None;
                var label = new Label(caption) { pickingMode = PickingMode.Ignore };
                label.style.fontSize = 18f;
                if (theme != null)
                {
                    CrescendoDecorations.StyleText(label, theme.Label, theme.Cream);
                    _prompts = new VisualElement { pickingMode = PickingMode.Ignore };
                    _prompts.AddToClassList("input-prompt-options");
                    Button.Add(_prompts);
                }
                Button.Add(label);
                group.Add(Button);

                var portraitSlot = new VisualElement { pickingMode = PickingMode.Ignore };
                // Reserve space for the portrait at its largest scale.
                portraitSlot.style.width = portraitSlot.style.height = 60f;
                portraitSlot.style.justifyContent = Justify.Center;
                portraitSlot.style.alignItems = Align.Center;
                portraitSlot.style.marginLeft = portraitSlot.style.marginRight = 4f;
                group.Insert(portraitAfter ? 1 : 0, portraitSlot);

                _portrait = new Image
                {
                    name = Button.name + "-portrait",
                    pickingMode = PickingMode.Ignore,
                    scaleMode = ScaleMode.ScaleToFit
                };
                _portrait.style.width = _portrait.style.height = PortraitSize;
                _portrait.style.paddingTop = _portrait.style.paddingBottom =
                    _portrait.style.paddingLeft = _portrait.style.paddingRight = 2f;
                _portrait.style.borderTopWidth = _portrait.style.borderBottomWidth =
                    _portrait.style.borderLeftWidth = _portrait.style.borderRightWidth = 3f;
                _portrait.style.borderTopLeftRadius = _portrait.style.borderTopRightRadius =
                    _portrait.style.borderBottomLeftRadius = _portrait.style.borderBottomRightRadius = PortraitSize * 0.5f;
                _portrait.style.overflow = Overflow.Hidden;
                portraitSlot.Add(_portrait);
                ClearFeedback();
            }

            internal void ShowFeedback(Player player)
            {
                _instrumentColor = player.CharacterTint;
                _portrait.image = player.Character?.Portrait;
                _portrait.style.visibility = _portrait.image != null ? Visibility.Visible : Visibility.Hidden;
                _portrait.style.backgroundColor = Color.Lerp(_surfaceColor, _instrumentColor, 0.16f);
                SetOutline(_portrait, _instrumentColor);
                _highlight?.RemoveFromHierarchy();
                if (_decorations != null)
                {
                    _highlight = CrescendoDecorations.Strip(new Label { pickingMode = PickingMode.Ignore },
                        _decorations.highlight, CrescendoDecorations.Alpha(_instrumentColor, 0.75f));
                    _highlight.style.position = Position.Absolute;
                    _highlight.style.left = _highlight.style.right = 0f;
                    _highlight.style.top = _highlight.style.bottom = 1f;
                    _highlight.style.alignSelf = Align.Stretch;
                    Button.Insert(0, _highlight);
                }
                _pressedAt = Time.unscaledTime;
                UpdateFeedback();
            }

            internal void RefreshPrompts(PromptControllers controllers)
            {
                if (_prompts != null)
                    InputPromptGlyphs.RefreshAlternatives(_prompts, _key, _face, _theme, controllers);
            }

            internal void UpdateFeedback()
            {
                if (float.IsNegativeInfinity(_pressedAt)) return;
                var age = Time.unscaledTime - _pressedAt;
                if (age >= FeedbackDuration)
                {
                    ClearFeedback();
                    return;
                }

                const float popPeak = 0.065f;
                var scale = age < popPeak
                    ? Mathf.SmoothStep(0.9f, 1.2f, age / popPeak)
                    : Mathf.SmoothStep(1.2f, 1f, Mathf.InverseLerp(popPeak, 0.22f, age));
                _portrait.style.scale = new Scale(new Vector3(scale, scale, 1f));
                _portrait.style.opacity = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.18f, FeedbackDuration, age));
                if (_highlight != null)
                    _highlight.style.opacity = Mathf.SmoothStep(1f, 0f, age / 0.3f);
            }

            internal void ClearFeedback()
            {
                _pressedAt = float.NegativeInfinity;
                _portrait.style.visibility = Visibility.Hidden;
                _portrait.image = null;
                _highlight?.RemoveFromHierarchy();
                _highlight = null;
            }

            private static void SetOutline(VisualElement element, Color color)
            {
                element.style.borderTopColor = element.style.borderBottomColor =
                    element.style.borderLeftColor = element.style.borderRightColor = color;
            }
        }
    }
}
