namespace Game50033
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Events;
    using UnityEngine.Playables;
    using UnityEngine.UIElements;

    /// <summary>
    /// The game's ending, played in the Boss 3 arena after the final Full Set victory (see
    /// <see cref="GameManager"/>). The joined players' siblings stand around the fallen DJ and talk, the camera
    /// pans across the crowd to Mom and Dad, then back to the celebrating siblings; the screen fades to black and
    /// "The End" fades in. The run summary follows, then everyone votes Main Menu or Lobby on the same screen.
    /// The real players are hidden (not moved) while puppet actors perform; the dialogue and skip come from
    /// <see cref="CutscenePlayer"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndingCutscene : MonoBehaviour
    {
        [Serializable]
        public struct Sibling
        {
            public CharacterDefinition character;
            [Tooltip("Speaker style used for this sibling's lines (name, colour, voice).")]
            public CutsceneSpeaker speaker;
            public CutsceneActor actor;
        }

        [SerializeField] private EndingCutsceneTuning tuning;
        [SerializeField] private MainMenuTuning menuTuning;

        [Header("Cutscene")]
        [Tooltip("Inactive until the ending plays: the director, dialogue view and cutscene player.")]
        [SerializeField] private GameObject cutsceneRoot;
        [SerializeField] private CutscenePlayer cutscenePlayer;
        [SerializeField] private CutsceneDialogueView view;
        [SerializeField] private PlayableDirector director;

        [Header("Cast")]
        [Tooltip("Inactive until the ending plays: the fallen DJ, the siblings and the parents.")]
        [SerializeField] private GameObject castRoot;
        [SerializeField] private Sibling[] siblings = Array.Empty<Sibling>();
        [SerializeField] private CutsceneActor[] parents = Array.Empty<CutsceneActor>();

        [Header("The End")]
        [Tooltip("Inactive until the cutscene ends: black screen, title and the final vote.")]
        [SerializeField] private UIDocument endScreen;

        [Header("Audio")]
        [Tooltip("Loops the crowd cheer (Ending Cutscene Tuning > Crowd).")]
        [SerializeField] private AudioSource crowdSource;
        [Tooltip("Plays the siblings' cheer sound (Ending Cutscene Tuning > Siblings).")]
        [SerializeField] private AudioSource cheerSource;

        [Tooltip("Raised under the black screen as the cast appears, e.g. to switch on the scene's Downed DJ.")]
        [SerializeField] private UnityEvent started = new();

        private static readonly CutsceneSpeaker[] Slots =
            { CutsceneSpeaker.Sibling1, CutsceneSpeaker.Sibling2, CutsceneSpeaker.Sibling3, CutsceneSpeaker.Sibling4 };

        private GameManager _game;
        private Camera _camera;
        private Vector3 _cameraOffset;
        private readonly List<CutsceneActor> _performers = new();
        private readonly List<Renderer> _hiddenRenderers = new();
        private readonly List<Canvas> _hiddenCanvases = new();
        private readonly List<VisualElement> _hiddenUi = new();
        private bool _cameraDriven;
        private bool _celebrating;
        private Label _title;
        private VisualElement _choice;
        private Label _choiceCount;
        private VoteBoard _vote;
        private int _voteCount = -1;
        private bool _choosing;
        private bool _crowdStarted;
        private Coroutine _crowdFade;

        public bool IsPlaying { get; private set; }

        private void Awake()
        {
            if (cutsceneRoot != null) cutsceneRoot.SetActive(false);
            if (castRoot != null) castRoot.SetActive(false);
            if (endScreen != null) endScreen.gameObject.SetActive(false);
        }

        /// <summary>Hides the victory screen and plays the ending; <paramref name="onTitleShown"/> runs once "The End" has held.</summary>
        public void Play(GameManager game, Action onTitleShown)
        {
            if (IsPlaying) return;
            if (tuning == null || cutscenePlayer == null || view == null || director == null || cutsceneRoot == null)
            {
                Debug.LogError("EndingCutscene is missing its tuning or cutscene parts; skipping to the summary.", this);
                onTitleShown?.Invoke();
                return;
            }

            IsPlaying = true;
            _game = game;
            StartCoroutine(Run(onTitleShown));
        }

        private IEnumerator Run(Action onTitleShown)
        {
            // fade the victory screen out under the letterbox before swapping in the cast.
            cutsceneRoot.SetActive(true);
            view.HideLine();
            view.SetSkipProgress(0f);
            for (var t = 0f; t < tuning.fadeToBlackSeconds; t += Time.unscaledDeltaTime)
            {
                view.SetFade(t / tuning.fadeToBlackSeconds);
                yield return null;
            }
            view.SetFade(1f);

            HidePlayersAndUi();
            started.Invoke();
            // the DJ lies on the stage as the cast's fallen sprite (normally the boss is already gone after its death).
            foreach (var boss in FindObjectsByType<BaseBoss>(FindObjectsSortMode.None))
                if (boss.gameObject.scene == gameObject.scene) boss.gameObject.SetActive(false);
            CastSiblings();
            if (castRoot != null) castRoot.SetActive(true);
            foreach (var parent in parents)
                if (parent != null) parent.cheering = true;

            _camera = Camera.main;
            if (_camera != null)
            {
                // keep the gameplay camera's angle: shots move the point it looks at and its size.
                var ray = new Ray(_camera.transform.position, _camera.transform.forward);
                var ground = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var distance)
                    ? ray.GetPoint(distance) : _camera.transform.position;
                _cameraOffset = _camera.transform.position - ground;
                _cameraDriven = true;
                DriveCamera();
            }

            var finished = false;
            cutscenePlayer.SetFades(tuning.fadeInSeconds, tuning.fadeOutSeconds);
            cutscenePlayer.LineShown += OnLineShown;
            cutscenePlayer.Finishing += OnCutsceneFinishing;
            cutscenePlayer.Play(() => finished = true, _game);
            while (!finished) yield return null;

            // the screen is black: drop the arena behind the end screen and bring in the title.
            ShowEndScreen();
            cutsceneRoot.SetActive(false);
            for (var t = 0f; t < tuning.titleFadeSeconds; t += Time.unscaledDeltaTime)
            {
                if (_title != null) _title.style.opacity = t / tuning.titleFadeSeconds;
                yield return null;
            }
            if (_title != null) _title.style.opacity = 1f;
            yield return new WaitForSecondsRealtime(tuning.titleHoldSeconds);

            // the run summary draws over the end screen; it needs the HUD (award panels) and results UI back.
            RestoreUi();
            onTitleShown?.Invoke();
        }

        /// <summary>After the run summary is confirmed: hide it and let everyone vote Main Menu or Lobby.</summary>
        public void ShowEndChoice()
        {
            if (_choosing || endScreen == null) return;
            _choosing = true;
            HideUi();
            ShowEndScreen();
            if (_title != null) _title.style.opacity = 1f;
            if (_choice == null || menuTuning == null) return;

            _choice.style.display = DisplayStyle.Flex;
            _vote = new VoteBoard(_choice, menuTuning.theme, menuTuning.decorations, playerMap: true, allowUnconfirm: true);
            _vote.Open(tuning.mainMenuOption, tuning.lobbyOption, 1, -1);
            // the press that confirmed the summary must not also vote.
            _vote.RequireRelease();
            _voteCount = -1;
        }

        private void Update()
        {
            if (_choosing && _vote != null && _game != null && !_game.IsGamePaused && !GameManager.IsSceneLoading)
            {
                var winner = _vote.Update(_game.Players);
                var count = _vote.ConfirmedCount * 10 + _vote.ParticipantCount;
                if (count != _voteCount && _choiceCount != null)
                {
                    _voteCount = count;
                    _choiceCount.text = $"{tuning.choiceInstructions}  ({_vote.ConfirmedCount}/{_vote.ParticipantCount})";
                }
                if (winner >= 0)
                {
                    _vote = null;
                    if (winner == 0) _game.ReturnToMainMenu();
                    else _game.ReturnToLobby();
                }
            }
        }

        private void LateUpdate()
        {
            if (!_cameraDriven || _camera == null) return;
            DriveCamera();

            if (!_celebrating && director.time >= tuning.celebrateFrom)
            {
                _celebrating = true;
                foreach (var actor in _performers) actor.cheering = true;
            }

            if (!_crowdStarted && director.time >= tuning.crowdCheerFrom)
            {
                _crowdStarted = true;
                if (crowdSource != null && tuning.crowdCheer.clip != null)
                {
                    crowdSource.clip = tuning.crowdCheer.clip;
                    crowdSource.loop = true;
                    crowdSource.volume = 0f;
                    crowdSource.Play();
                    _crowdFade = StartCoroutine(FadeCrowd(tuning.crowdCheer.volume, tuning.crowdCheerFadeIn));
                }
            }
        }

        private void OnLineShown(string lineId)
        {
            if (lineId != tuning.cheerLineId || cheerSource == null || tuning.cheerSound.clip == null) return;
            cheerSource.PlayOneShot(tuning.cheerSound.clip, tuning.cheerSound.volume);
        }

        // the crowd fades out with the screen.
        private void OnCutsceneFinishing()
        {
            if (crowdSource == null || !_crowdStarted || crowdSource.clip == null) return;
            if (_crowdFade != null) StopCoroutine(_crowdFade);
            _crowdFade = StartCoroutine(FadeCrowd(0f, tuning.fadeOutSeconds));
        }

        private IEnumerator FadeCrowd(float to, float seconds)
        {
            var from = crowdSource.volume;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                crowdSource.volume = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            crowdSource.volume = to;
            if (to <= 0f) crowdSource.Stop();
        }

        private void DriveCamera()
        {
            var shots = tuning.shots;
            if (shots == null || shots.Length == 0) return;

            var time = (float)director.time;
            var from = shots[0];
            var to = shots[0];
            for (var i = 0; i < shots.Length; i++)
            {
                to = shots[i];
                if (time <= shots[i].time) break;
                from = shots[i];
            }
            var span = to.time - from.time;
            var blend = span > 0.0001f ? Mathf.SmoothStep(0f, 1f, (time - from.time) / span) : 1f;
            var focus = Vector3.Lerp(from.focus, to.focus, blend);
            _camera.transform.position = focus + _cameraOffset;
            _camera.orthographicSize = Mathf.Lerp(from.size, to.size, blend);
        }

        // the joined players' siblings, in join order, take the slots their lines are written for.
        private void CastSiblings()
        {
            _performers.Clear();
            var members = new List<CutscenePlayer.CastMember>();
            var speakers = new List<CutsceneSpeaker>();
            var players = new List<Player>();
            if (_game != null)
                foreach (var player in _game.Players)
                    if (player != null && player.Character != null) players.Add(player);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            foreach (var sibling in siblings)
                if (sibling.actor != null) sibling.actor.gameObject.SetActive(false);

            foreach (var player in players)
            {
                var index = Array.FindIndex(siblings, s => s.character == player.Character && s.actor != null);
                if (index < 0 || _performers.Contains(siblings[index].actor)) continue;
                AddPerformer(siblings[index], members, speakers);
            }
            // nobody to cast (e.g. started without players): the whole band.
            if (_performers.Count == 0)
                foreach (var sibling in siblings)
                    if (sibling.actor != null) AddPerformer(sibling, members, speakers);
            if (_performers.Count == 0) return;

            var layout = _performers.Count switch
            {
                1 => new[] { new Vector3(0f, 0f, -1.1f) },
                2 => tuning.twoSiblings,
                3 => tuning.threeSiblings,
                _ => tuning.fourSiblings
            };
            var centre = tuning.stageCentre;
            for (var i = 0; i < _performers.Count; i++)
            {
                var actor = _performers[i];
                var offset = layout != null && layout.Length > 0 ? layout[Mathf.Min(i, layout.Length - 1)] : Vector3.zero;
                actor.transform.position = centre + offset;
                actor.facing = offset.x > 0f ? -1f : 1f;
                actor.cheering = false;
                actor.gameObject.SetActive(true);
            }

            for (var i = 0; i < Slots.Length; i++)
                cutscenePlayer.SetSpeakerAlias(Slots[i], speakers[i % speakers.Count]);
            foreach (var actor in _performers)
                members.Add(new CutscenePlayer.CastMember { speaker = CutsceneSpeaker.AllSiblings, actor = actor });
            foreach (var parent in parents)
                if (parent != null && TryGetParentSpeaker(parent, out var speaker))
                    members.Add(new CutscenePlayer.CastMember { speaker = speaker, actor = parent });
            cutscenePlayer.SetCast(members.ToArray());
        }

        private void AddPerformer(Sibling sibling, List<CutscenePlayer.CastMember> members, List<CutsceneSpeaker> speakers)
        {
            if (_performers.Count >= Slots.Length) return;
            _performers.Add(sibling.actor);
            speakers.Add(sibling.speaker);
            members.Add(new CutscenePlayer.CastMember { speaker = sibling.speaker, actor = sibling.actor });
        }

        private static bool TryGetParentSpeaker(CutsceneActor parent, out CutsceneSpeaker speaker)
        {
            // parents are named after their speaker in the prefab (Mom, Dad).
            return Enum.TryParse(parent.name, out speaker);
        }

        private void ShowEndScreen()
        {
            if (endScreen == null) return;
            var first = !endScreen.gameObject.activeSelf;
            endScreen.gameObject.SetActive(true);
            if (!first && _title != null) return;

            var root = endScreen.rootVisualElement;
            _title = root.Q<Label>("ending-title");
            _choice = root.Q("ending-choice");
            _choiceCount = root.Q<Label>("ending-instructions");
            if (_choice != null) _choice.style.display = DisplayStyle.None;
            if (_title != null)
            {
                _title.text = tuning.title;
                _title.style.opacity = 0f;
            }
            if (menuTuning == null) return;
            var controls = new CrescendoMenuControls(menuTuning);
            if (_title != null)
            {
                controls.StyleHeading(_title);
                _title.style.fontSize = tuning.titleSize;
            }
            if (_choiceCount != null) controls.StyleText(_choiceCount, menuTuning.theme.Body, menuTuning.theme.MutedText, 16f);
        }

        // the real players and their HUD stay where they are, just hidden, while the puppets perform.
        private void HidePlayersAndUi()
        {
            if (_game != null)
            {
                foreach (var player in _game.Players)
                {
                    if (player == null) continue;
                    foreach (var renderer in player.GetComponentsInChildren<Renderer>())
                        if (renderer.enabled)
                        {
                            renderer.enabled = false;
                            _hiddenRenderers.Add(renderer);
                        }
                    foreach (var canvas in player.GetComponentsInChildren<Canvas>())
                        if (canvas.enabled)
                        {
                            canvas.enabled = false;
                            _hiddenCanvases.Add(canvas);
                        }
                }
            }
            HideUi();
        }

        // the persistent HUD row and the victory results would sit over the cutscene.
        private void HideUi()
        {
            foreach (var document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (document == endScreen || document.rootVisualElement == null) continue;
                if (!document.TryGetComponent<GameplayHUD>(out _) && !document.TryGetComponent<ResultMenu>(out _)) continue;
                var root = document.rootVisualElement;
                if (root.style.display == DisplayStyle.None) continue;
                root.style.display = DisplayStyle.None;
                _hiddenUi.Add(root);
            }
        }

        private void RestoreUi()
        {
            foreach (var root in _hiddenUi)
                if (root != null) root.style.display = StyleKeyword.Null;
            _hiddenUi.Clear();
        }

        private void OnDestroy()
        {
            // the players persist into the next scene; give them back everything this hid.
            foreach (var renderer in _hiddenRenderers)
                if (renderer != null) renderer.enabled = true;
            foreach (var canvas in _hiddenCanvases)
                if (canvas != null) canvas.enabled = true;
            _hiddenRenderers.Clear();
            _hiddenCanvases.Clear();
            RestoreUi();
        }
    }
}
