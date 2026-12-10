namespace Game50033
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.Playables;
    using UnityEngine.Timeline;

    /// <summary>
    /// Plays a Timeline cutscene with dialogue. Each Dialogue clip shows its line when it starts, and the
    /// Timeline holds at the clip's end until any player presses A / E (or Space, Enter, left click).
    /// Pressing while a page types out shows all of it; pressing again turns to the line's next page,
    /// then closes the line after its last page. Holding the same button skips the cutscene.
    /// Works with nobody joined: input is read from every keyboard, mouse and gamepad directly.
    /// When it ends it loads the next scene: through the scene's GameManager in a run, otherwise the lobby.
    /// A cutscene started from code (<see cref="Play"/>) instead hands control back to its caller after the fade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CutscenePlayer : MonoBehaviour
    {
        [Serializable]
        public struct CastMember
        {
            public CutsceneSpeaker speaker;
            public CutsceneActor actor;
        }

        [SerializeField] private PlayableDirector director;
        [SerializeField] private CutsceneDialogueView view;
        [SerializeField] private CutsceneTuning tuning;
        [SerializeField] private DialogueScript script;
        [Tooltip("Which actor hops when each speaker talks.")]
        [SerializeField] private CastMember[] cast = Array.Empty<CastMember>();
        [Tooltip("Plays each speaker's voice blips while their text types out. Optional.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Off: waits for Play() from code (the ending) instead of starting with the scene.")]
        [SerializeField] private bool playOnStart = true;
        [Tooltip("Seconds; negative uses the shared Cutscene Tuning fades.")]
        [SerializeField] private float fadeInSeconds = -1f;
        [SerializeField] private float fadeOutSeconds = -1f;

        [Header("When it ends")]
        [Tooltip("Cutscenes inside a run: the scene's GameManager loads the next scene of the run.")]
        [SerializeField] private GameManager gameManager;
        [Tooltip("Without a GameManager (the game intro), this flow's lobby scene is loaded.")]
        [SerializeField] private GameFlow flow;
        [Tooltip("Raised once when the cutscene ends or is skipped, as the fade-out begins (e.g. start the next scene's music so it carries over).")]
        [SerializeField] private UnityEngine.Events.UnityEvent finished = new();

        private struct Cue
        {
            public double start;
            public double end;
            public string id;
        }

        private readonly List<Cue> _cues = new();
        private int _nextCue;
        private int _currentCue = -1;
        private int _shownFrame;
        private string[] _pages = Array.Empty<string>();
        private int _page;
        private string _speakerName;
        private Color _speakerColor;
        private CutsceneTuning.SpeakerStyle _speakerStyle;
        private int _lettersSinceBlip;
        private float _shownCharacters;
        private bool _holding;
        private float _skipHeldSince = -1f;
        private bool _finishing;
        private bool _started;
        private Coroutine _fadeIn;
        private Action _onFinished;
        private bool _pausedByGame;
        private readonly Dictionary<CutsceneSpeaker, CutsceneSpeaker> _aliases = new();

        private float FadeInSeconds => fadeInSeconds >= 0f ? fadeInSeconds : tuning.fades.fadeInSeconds;
        private float FadeOutSeconds => fadeOutSeconds >= 0f ? fadeOutSeconds : tuning.fades.fadeOutSeconds;

        /// <summary>Lines written for <paramref name="slot"/> are spoken by <paramref name="speaker"/>.</summary>
        public void SetSpeakerAlias(CutsceneSpeaker slot, CutsceneSpeaker speaker) => _aliases[slot] = speaker;

        /// <summary>Raised with the line id each time a dialogue line appears.</summary>
        public event Action<string> LineShown;

        /// <summary>Raised once as the cutscene ends or is skipped, when its fade-out begins.</summary>
        public event Action Finishing;

        /// <summary>Overrides this cutscene's fades (seconds), e.g. from a feature's own tuning.</summary>
        public void SetFades(float fadeIn, float fadeOut)
        {
            fadeInSeconds = fadeIn;
            fadeOutSeconds = fadeOut;
        }

        /// <summary>Replaces who hops for each speaker (for a cast chosen at runtime).</summary>
        public void SetCast(CastMember[] members) => cast = members ?? Array.Empty<CastMember>();

        /// <summary>
        /// Starts a cutscene that does not play on start. When it ends (or is skipped) the screen fades to black
        /// and <paramref name="onFinished"/> runs instead of loading a scene.
        /// </summary>
        public void Play(Action onFinished, GameManager pauseWith = null)
        {
            if (_started || _finishing) return;
            if (pauseWith != null) gameManager = pauseWith;
            _onFinished = onFinished;
            StartCoroutine(Begin());
        }

        private IEnumerator Start()
        {
            if (!playOnStart) yield break;
            yield return Begin();
        }

        private IEnumerator Begin()
        {
            if (director == null || view == null || tuning == null || script == null)
            {
                Debug.LogError("CutscenePlayer is missing its director, view, tuning or script.", this);
                enabled = false;
                yield break;
            }

            CollectCues();
            view.HideLine();
            view.SetSkipProgress(0f);
            view.SetFade(1f);
            // Timeline audio runs on the audio (DSP) clock. Driving the director by it too keeps music cues on
            // the same frame as the acting; on game time a loading hitch made the opening jam end early.
            director.timeUpdateMode = DirectorUpdateMode.DSPClock;
            // hold the last frame at the end, so actors don't snap back before the fade.
            director.extrapolationMode = DirectorWrapMode.Hold;

            // the first frames after a scene load can stall; on the audio clock the cutscene would jump ahead
            // behind the black screen, so start once the scene is running.
            yield return null;
            yield return null;
            if (_finishing) yield break;
            director.Play();
            _started = true;
            _fadeIn = StartCoroutine(Fade(1f, 0f, FadeInSeconds));
        }

        private void CollectCues()
        {
            _cues.Clear();
            if (director.playableAsset is not TimelineAsset timeline) return;

            foreach (var track in timeline.GetOutputTracks())
            {
                if (track is not DialogueTrack || track.muted) continue;
                foreach (var clip in track.GetClips())
                {
                    if (clip.asset is DialogueClip dialogue)
                        _cues.Add(new Cue { start = clip.start, end = clip.end, id = dialogue.lineId });
                }
            }

            _cues.Sort((a, b) => a.start.CompareTo(b.start));
        }

        private void Update()
        {
            if (_finishing || !_started) return;

            // the pause menu stops the cutscene; the director runs on the audio clock, so hold it by hand.
            if (gameManager != null && gameManager.IsGamePaused)
            {
                if (!_pausedByGame && director.state == PlayState.Playing)
                {
                    director.Pause();
                    _pausedByGame = true;
                }
                return;
            }
            if (_pausedByGame)
            {
                _pausedByGame = false;
                if (!_holding) director.Resume();
            }

            var blocked = GameManager.IsSceneLoading;
            var pressed = !blocked && AdvancePressed();
            if (!blocked && UpdateSkip(pressed)) return;

            var time = director.time;
            if (_currentCue < 0 && _nextCue < _cues.Count && time >= _cues[_nextCue].start) ShowCue(_nextCue++);

            if (_currentCue >= 0)
            {
                var cue = _cues[_currentCue];
                var length = view.LineLength;
                if (_shownCharacters < length)
                {
                    var before = Mathf.FloorToInt(_shownCharacters);
                    _shownCharacters = Mathf.Min(length, _shownCharacters + tuning.dialogue.charactersPerSecond * Time.deltaTime);
                    var after = Mathf.FloorToInt(_shownCharacters);
                    view.SetVisibleCharacters(after);
                    Babble(before, after);
                }

                // a press on the frame a line appears was meant for the line before it.
                if (pressed && Time.frameCount > _shownFrame)
                {
                    if (_shownCharacters < length)
                    {
                        _shownCharacters = length;
                        view.SetVisibleCharacters(length);
                    }
                    else if (_page + 1 < _pages.Length)
                    {
                        ShowPage(_page + 1);
                    }
                    else
                    {
                        CloseLine();
                    }
                }
                else if (!_holding && time >= cue.end)
                {
                    director.time = cue.end;
                    director.Evaluate();
                    director.Pause();
                    _holding = true;
                }
            }

            if (!_holding && _currentCue < 0 && _nextCue >= _cues.Count && director.time >= director.duration - 0.001)
                Finish();
        }

        /// <summary>Tracks the hold-to-skip; returns true once the cutscene is being skipped.</summary>
        private bool UpdateSkip(bool pressed)
        {
            if (pressed) _skipHeldSince = Time.unscaledTime;
            if (!AdvanceHeld()) _skipHeldSince = -1f;

            var progress = _skipHeldSince >= 0f ? (Time.unscaledTime - _skipHeldSince) / tuning.skip.holdSeconds : 0f;
            view.SetSkipProgress(progress);
            if (progress < 1f) return false;

            Finish();
            return true;
        }

        private void ShowCue(int index)
        {
            _currentCue = index;
            _shownFrame = Time.frameCount;

            var id = _cues[index].id;
            if (!script.TryGetLine(id, out var line))
            {
                Debug.LogWarning($"Cutscene line '{id}' is not in {script.name}.", this);
                _speakerStyle = null;
                _speakerName = "?";
                _speakerColor = Color.white;
                _pages = new[] { $"[missing line: {id}]" };
                ShowPage(0);
                return;
            }

            var speaker = _aliases.TryGetValue(line.speaker, out var alias) ? alias : line.speaker;
            var style = tuning.GetSpeaker(speaker);
            _speakerStyle = style;
            _speakerName = style != null ? style.Name : speaker.ToString();
            _speakerColor = style != null ? style.Color : Color.white;
            _pages = line.Pages;
            ShowPage(0);
            foreach (var member in cast)
            {
                if (member.speaker == speaker && member.actor != null) member.actor.Speak();
            }
            LineShown?.Invoke(id);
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

        private void CloseLine()
        {
            view.HideLine();
            _currentCue = -1;
            if (!_holding) return;
            _holding = false;
            director.Resume();
        }

        /// <summary>
        /// Starts the outgoing scene transition while the Timeline keeps playing underneath.
        /// Hook a Timeline Signal to this to end before the Timeline's last frame; otherwise the end of the
        /// Timeline (or a skip) ends it.
        /// </summary>
        public void EndCutscene() => Finish();

        private void Finish()
        {
            if (_finishing) return;
            _finishing = true;
            finished.Invoke();
            Finishing?.Invoke();
            view.HideLine();
            view.SetSkipProgress(0f);
            if (_fadeIn != null) StopCoroutine(_fadeIn);
            StartCoroutine(FinishRoutine());
        }

        private IEnumerator FinishRoutine()
        {
            if (_onFinished != null)
            {
                yield return Fade(0f, 1f, FadeOutSeconds);
                _onFinished();
                yield break;
            }

            var transitions = gameManager != null ? gameManager.Flow?.transitions : flow?.transitions;
            if (!SceneHalftoneWipe.CanPlay(transitions))
                yield return Fade(0f, 1f, FadeOutSeconds);
            if (gameManager != null) gameManager.LoadNext();
            else GameManager.LoadSceneAsync(flow != null ? flow.lobbyScene : SceneNames.Lobby, transitions);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                view.SetFade(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }

            view.SetFade(to);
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

        private static bool AdvanceHeld()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.isPressed || keyboard.spaceKey.isPressed
                    || keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed))
                return true;

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed) return true;

            foreach (var gamepad in Gamepad.all)
                if (gamepad.buttonSouth.isPressed) return true;
            return false;
        }
    }
}
