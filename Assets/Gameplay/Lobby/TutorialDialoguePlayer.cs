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
        [Serializable]
        public struct LineImage
        {
            public string lineId;
            public Sprite image;
        }

        [SerializeField] private CutsceneDialogueView view;
        [SerializeField] private CutsceneTuning tuning;
        [SerializeField] private DialogueScript script;
        [Tooltip("Lines played by Play() with no arguments. Tutorial steps pass their own lines instead.")]
        [SerializeField] private string[] lineIds = Array.Empty<string>();
        [Tooltip("Optional: an icon shown at the start of these lines.")]
        [SerializeField] private LineImage[] lineImages = Array.Empty<LineImage>();
        [Tooltip("Plays each speaker's voice blips while their text types out. Optional.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Raised each time a set of lines finishes.")]
        [SerializeField] private UnityEvent finished = new();

        public UnityEvent Finished => finished;
        public bool IsPlaying { get; private set; }

        private string[] _playing = Array.Empty<string>();   // the lines currently being played
        private int _line;
        private string[] _pages = Array.Empty<string>();
        private int _page;
        private float _shownCharacters;
        private int _shownFrame;
        private string _speakerName;
        private Color _speakerColor;
        private CutsceneTuning.SpeakerStyle _speakerStyle;
        private int _lettersSinceBlip;

        private void Awake()
        {
            if (!view) return;
            // The cutscene document starts with a black overlay. Mount it only when the lobby runs.
            view.GetComponent<UIDocument>().enabled = true;
            view.enabled = true;
        }

        private void Start()
        {
            if (view == null) return;
            view.HideLine();
            view.SetSkipProgress(0f);
            view.SetFade(0f);

            var skip = view.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.Q("skip");
            var barTop = view.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.Q("bar-top");
            var barBottom = view.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.Q("bar-bottom");
            if (skip != null) skip.style.display = UnityEngine.UIElements.DisplayStyle.None;
            if (barTop != null) barTop.style.display = UnityEngine.UIElements.DisplayStyle.None;
            if (barBottom != null) barBottom.style.display = UnityEngine.UIElements.DisplayStyle.None;

        }

        public void Play() => Play(lineIds);

        public void Play(string[] ids)
        {
            if (IsPlaying) return;
            if (view == null || tuning == null || script == null)
            {
                Debug.LogError("TutorialDialoguePlayer is missing its view, tuning or script.", this);
                return;
            }
            if (ids == null || ids.Length == 0)
            {
                finished.Invoke();
                return;
            }

            _playing = ids;
            IsPlaying = true;
            ShowLine(0);
        }

        private void Update()
        {
            if (!IsPlaying) return;

            // type the page out (unscaled, so it still works while the game is paused)
            var length = view.LineLength;
            if (_shownCharacters < length)
            {
                var before = Mathf.FloorToInt(_shownCharacters);
                _shownCharacters = Mathf.Min(length, _shownCharacters + tuning.dialogue.charactersPerSecond * Time.unscaledDeltaTime);
                var after = Mathf.FloorToInt(_shownCharacters);
                view.SetVisibleCharacters(after);
                Babble(before, after);
            }

            // a press on the frame a line appears was meant for the line before it.
            if (!AdvancePressed() || Time.frameCount <= _shownFrame) return;

            if (_shownCharacters < length)
            {
                _shownCharacters = length;
                view.SetVisibleCharacters(length);
            }
            else if (_page + 1 < _pages.Length) ShowPage(_page + 1);
            else if (_line + 1 < _playing.Length) ShowLine(_line + 1);
            else Finish();
        }

        private void ShowLine(int index)
        {
            _line = index;
            _shownFrame = Time.frameCount;

            var id = _playing[index];
            view.ShowImage(FindImage(id));   // null hides it for lines without an icon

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

            var style = tuning.GetSpeaker(line.speaker);
            _speakerStyle = style;
            _speakerName = style != null ? style.Name : line.speaker.ToString();
            _speakerColor = style != null ? style.Color : Color.white;
            _pages = line.Pages;
            ShowPage(0);
        }

        private Sprite FindImage(string lineId)
        {
            foreach (var entry in lineImages)
                if (entry.lineId == lineId) return entry.image;
            return null;
        }

        private void ShowPage(int page)
        {
            _page = page;
            _shownCharacters = 0f;
            // the first letter of every page blips, then every few letters after it.
            _lettersSinceBlip = int.MaxValue / 2;
            view.ShowLine(_speakerName, _speakerColor, _pages[page]);
        }

        /// <summary>Gibberish talking: a voice blip every few letters while a page types out.</summary>
        private void Babble(int fromCharacter, int toCharacter)
        {
            var style = _speakerStyle;
            if (voiceSource == null || style == null || style.voice == null) return;

            var text = _pages[_page];
            for (var i = fromCharacter; i < toCharacter && i < text.Length; i++)
            {
                if (!char.IsLetterOrDigit(text[i])) continue;
                if (++_lettersSinceBlip < style.charactersPerBlip) continue;
                _lettersSinceBlip = 0;
                voiceSource.pitch = UnityEngine.Random.Range(style.voicePitch.x, style.voicePitch.y);
                voiceSource.PlayOneShot(style.voice, style.voiceVolume);
            }
        }

        private void Finish()
        {
            IsPlaying = false;
            view.HideLine();
            finished.Invoke();
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame
                    || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                return true;

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

            foreach (var gamepad in Gamepad.all)
                if (gamepad.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }
    }
}