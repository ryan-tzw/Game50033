namespace Game50033
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.SceneManagement;

    public enum GameState
    {
        Lobby,
        Cutscene,
        Encounter,
        Victory,
        Defeat,
    }

    internal enum DefeatAction { RetryEncounter, BackToLobby }

    /// <summary>
    /// Scene-local owner of the game's state (lobby, cutscene, encounter, victory, defeat) and of moving
    /// between scenes in the order set by <see cref="GameFlow"/>. Put one in every scene of the flow.
    /// It resets players at encounter boundaries. Modal results wait for every player to press Special
    /// (E / bottom face button). Other victories stand everyone up to use the scene's VictoryReadyZone.
    /// What happens inside a fight belongs to the scene's EncounterManager, which reports the outcome here.
    ///
    /// Players, device pairing and Full Set run records live on the persistent GameSession root.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [Tooltip("Final boss scene only: the game's ending, played after the last Full Set victory and before the run summary.")]
        [SerializeField] private EndingCutscene finale;

        private GameSession _session;
        internal IReadOnlyList<Player> Players => _session != null ? _session.Players : Array.Empty<Player>();
        internal IReadOnlyDictionary<int, RunEncounterResult> RunResults => _session?.RunResults;
        private readonly HashSet<Player> _ready = new();
        private readonly HashSet<Player> _confirmReleased = new();
        private readonly Dictionary<Player, int> _awardInspectionSteps = new();
        private readonly HashSet<Player> _awardInspectionNavigationHeld = new();
        private readonly HashSet<Player> _awardInspectionReleased = new();
        private readonly HashSet<Player> _awardInspectionConsumed = new();
        private float _readyOpensAt;
        private bool _loading;
        private bool _finaleStarted;
        // F1 "Play ending" from another scene: start the ending once the finale scene's fight begins.
        private static bool _debugEndingPending;
        // F1 "Lose fight (bus ride)": this defeat plays the ride in any mode.
        private bool _debugRideNext;
        private bool _leavingForRide;
        private float _cinematicTimeScale = 1f;
        internal static bool IsSceneLoading { get; private set; }
        private static float _timeScaleBeforeLoad;
        private static bool _wipeActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSceneLoad()
        {
            IsSceneLoading = false;
            _wipeActive = false;
            SceneManager.sceneLoaded -= FinishSceneLoad;
        }

        private static void FinishSceneLoad(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            SceneManager.sceneLoaded -= FinishSceneLoad;
            Time.timeScale = _timeScaleBeforeLoad;
            if (!_wipeActive) IsSceneLoading = false;
        }

        private static void FinishWipe(bool loaded)
        {
            _wipeActive = false;
            IsSceneLoading = false;
            if (loaded) return;
            SceneManager.sceneLoaded -= FinishSceneLoad;
            Time.timeScale = _timeScaleBeforeLoad;
            SoundCue.CancelSceneTransition();
        }

        public GameState State { get; private set; }
        public GameFlow Flow => flow;
        public GameMode Mode => _session != null ? _session.Mode : GameMode.BandPractice;
        internal bool ShowFullSetSummary { get; private set; }
        internal bool VictoryLeadsToFullSetSummary => State == GameState.Victory && !ShowFullSetSummary
            && Mode == GameMode.FullSet && flow.runScenes.Length > 0
            && flow.RunIndex(gameObject.scene.name) == flow.runScenes.Length - 1
            && _session.NextFullSetEncounter == flow.runScenes.Length;
        internal bool UsesResultReadyUp => State == GameState.Defeat || ShowFullSetSummary;
        // the game's ending showed its run summary; confirming it opens the Main Menu / Lobby vote.
        internal bool SummaryLeadsToEndChoice => _finaleStarted && finale != null && ShowFullSetSummary;
        internal bool CanChooseDefeatAction => State == GameState.Defeat && Mode == GameMode.BandPractice;
        internal bool ToggleResultInspection { get; set; } = true;
        internal int? InspectedAwardStep(Player player) => _awardInspectionSteps.TryGetValue(player, out var step) ? step : null;

        /// <summary>Old state, new state.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>Raised when encounter setup has finished, just before the state becomes Encounter.</summary>
        public event Action EncounterReset;
        internal event Action<bool> EncounterEnding;
        internal event Action DefeatActionChanged;
        internal event Action FullSetSummaryOpened;

        /// <summary>Raised when the ready count or selected action changes on a modal results screen.</summary>
        public event Action ReadyChanged;

        public bool IsShowingResults => State is GameState.Victory or GameState.Defeat;
        public int ReadyCount => _ready.Count;
        public int PlayerCount => Players.Count;
        public bool IsReady(Player player) => _ready.Contains(player);
        public bool IsGamePaused { get; private set; }
        internal float CinematicTimeScale => _cinematicTimeScale;
        [SerializeField] private GameObject pauseMenu;
        [SerializeField] private GameObject tutorialPromptMenu;
        [SerializeField] private LobbyTutorial lobbyTutorial;
        private bool _tutorialPromptOpen;
        private bool _tutorialPromptShown;
        public bool IsTutorialPromptOpen => _tutorialPromptOpen;
        internal bool IsTutorialSkipVote { get; private set; }
        public event Action TutorialAccepted;

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            if (flow == null)
            {
                Debug.LogError($"{nameof(GameManager)} requires a {nameof(GameFlow)} asset.", this);
                enabled = false;
                return;
            }

            State = flow.IsLobby(SceneManager.GetActiveScene().name) ? GameState.Lobby : GameState.Cutscene;
        }

        private void OnEnable()
        {
            if (_session == null) return;
            _session.PlayerRegistered += HandlePlayerRegistered;
            _session.PlayerUnregistered += HandlePlayerUnregistered;
            IsGamePaused = false;
        }

        private void OnDisable()
        {
            if (IsGamePaused) AudioListener.pause = false;
            if (_cinematicTimeScale != 1f || IsGamePaused)
            {
                _cinematicTimeScale = 1f;
                Time.timeScale = 1f;
            }
            if (_session == null) return;
            _session.PlayerRegistered -= HandlePlayerRegistered;
            _session.PlayerUnregistered -= HandlePlayerUnregistered;
        }

        private void HandlePlayerRegistered(Player player)
        {
            if (UsesResultReadyUp) ReadyChanged?.Invoke();
        }

        private void HandlePlayerUnregistered(Player player)
        {
            _ready.Remove(player);
            _confirmReleased.Remove(player);
            _awardInspectionSteps.Remove(player);
            _awardInspectionNavigationHeld.Remove(player);
            _awardInspectionReleased.Remove(player);
            if (UsesResultReadyUp) ReadyChanged?.Invoke();
        }

        private void Start()
        {
            if (finale == null && State != GameState.Lobby) _debugEndingPending = false;
            if (State != GameState.Lobby) return;

            // back in the lobby: everyone stands up fresh and new players may join again.
            _session?.ClearRun();
            _session?.Debug.ResetModifiers();
            ResetPlayers();
            if (IsSceneLoading)
            {
                PlayerInputManager.instance?.DisableJoining();
                StartCoroutine(EnableLobbyJoiningAfterLoad());
            }
            else if (PlayerInputManager.instance != null) PlayerInputManager.instance.EnableJoining();
        }

        private IEnumerator EnableLobbyJoiningAfterLoad()
        {
            while (IsSceneLoading) yield return null;
            if (State == GameState.Lobby && PlayerInputManager.instance != null)
                PlayerInputManager.instance.EnableJoining();
        }

        private void Update()
        {
            if (IsSceneLoading) return;
            if (_debugEndingPending && CanDebugPlayEnding) StartDebugEnding();
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame))
            {
                if (IsGamePaused && pauseMenu && pauseMenu.TryGetComponent(out PauseMenu presentation)
                    && presentation.TryCloseSettings()) return;
                TogglePauseMenu();
            }
            if (!CanReadResultsInput) return;

            // the retry or lobby choice is a vote drawn by the result menu
            if (CanChooseDefeatAction) return;

            var players = Players;
            if (ShowFullSetSummary) UpdateAwardInspection(players);

            var readyChanged = false;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || !player.SpecialInputEnabled || _awardInspectionConsumed.Contains(player)) continue;
                if (!player.SpecialHeld) _confirmReleased.Add(player);
                else if (_confirmReleased.Contains(player) && player.SpecialPressedThisFrame)
                    readyChanged |= _ready.Add(player);
            }
            if (readyChanged) ReadyChanged?.Invoke();

            if (players.Count > 0 && _ready.Count >= players.Count) Continue();
        }

        private void UpdateAwardInspection(IReadOnlyList<Player> players)
        {
            _awardInspectionConsumed.Clear();
            foreach (var player in players)
            {
                if (player == null) continue;
                var action = player.InspectionAction;
                if (action == null || !action.enabled)
                {
                    _awardInspectionSteps.Remove(player);
                    _awardInspectionReleased.Remove(player);
                    _awardInspectionNavigationHeld.Remove(player);
                    continue;
                }
                if (!action.IsPressed()) _awardInspectionReleased.Add(player);
                var wasOpen = _awardInspectionSteps.TryGetValue(player, out var step);
                var canOpen = _awardInspectionReleased.Contains(player);
                var open = canOpen && (ToggleResultInspection ? wasOpen ^ action.WasPressedThisFrame() : action.IsPressed());
                if (open && !_session.HasRunAwardFor(player.PlayerIndex)) open = false;
                if (!open && !wasOpen) continue;

                _awardInspectionConsumed.Add(player);
                _confirmReleased.Remove(player);
                if (!open)
                {
                    _awardInspectionSteps.Remove(player);
                    _awardInspectionNavigationHeld.Remove(player);
                    continue;
                }

                if (!wasOpen)
                {
                    _awardInspectionNavigationHeld.Add(player);
                    if (_ready.Remove(player)) ReadyChanged?.Invoke();
                }
                var vertical = player.ReadInspectionVertical();
                if (Mathf.Abs(vertical) < .35f) _awardInspectionNavigationHeld.Remove(player);
                if (Mathf.Abs(vertical) >= .6f && _awardInspectionNavigationHeld.Add(player)) step += vertical < 0 ? 1 : -1;
                _awardInspectionSteps[player] = step;
            }
        }

        private bool CanReadResultsInput => UsesResultReadyUp && !IsGamePaused && !_loading && !IsSceneLoading
            && Time.time >= _readyOpensAt;

        internal bool CanVoteOnResults => CanChooseDefeatAction && CanReadResultsInput;

        // called by the result menu once everyone confirmed
        internal void ResolveDefeatVote(DefeatAction action)
        {
            if (!CanVoteOnResults) return;
            if (action == DefeatAction.RetryEncounter) RetryEncounter();
            else ReturnToLobby();
        }

        internal void NotifyDefeatPick() => DefeatActionChanged?.Invoke();

        /// <summary>Lobby: start a run from the first run scene.</summary>
        public void StartRun()
        {
            if (State != GameState.Lobby || !_tutorialPromptShown || _tutorialPromptOpen || PlayerCount < 2) return;
            if (_loading || IsSceneLoading) return;

            _session?.Debug.ResetModifiers();
            _session?.ClearRun();
            LoadScene(flow.FirstRunScene);
        }

        /// <summary>Cutscene: go on to the next scene of the run.</summary>
        public void LoadNext() => LoadScene(flow.NextAfter(SceneManager.GetActiveScene().name));

        public void ReturnToLobby() => LoadScene(flow.lobbyScene);
        public void ReturnToMainMenu() => LoadScene(flow.homeScene);

        internal bool CanRetryEncounter => Mode == GameMode.BandPractice && IsEncounterScene;

        internal void RetryEncounter()
        {
            if (CanRetryEncounter) LoadScene(SceneManager.GetActiveScene().path);
        }

        /// <summary>Enter the encounter after its players have been reset and placed.</summary>
        public void BeginEncounter()
        {
            if (State is GameState.Encounter || _loading) return;

            EncounterReset?.Invoke();
            _debugRideNext = false;
            SetState(GameState.Encounter);
        }

        /// <summary>
        /// Called by the EncounterManager when the fight is decided. The flow decides what follows from the mode:
        /// a win goes to the victory zone; a Band Practice loss to the retry vote; a Full Set loss ends the run,
        /// so the boarding school bus ride plays and the run summary opens over its black screen.
        /// </summary>
        public void EndEncounter(bool victory)
        {
            if (State != GameState.Encounter) return;

            EncounterEnding?.Invoke(victory);

            if (victory)
            {
                // everyone stands up and keeps moving, so they can walk to the ready circle.
                ResetPlayers();
                OpenEncounterResults(GameState.Victory, fullSetSummary: false);
                return;
            }

            // freeze players in place; input stays active so they can ready up.
            foreach (var player in Players)
                if (player != null) player.enabled = false;

            var runLost = Mode == GameMode.FullSet;
            var ride = runLost || _debugRideNext;
            _debugRideNext = false;
            if (ride && CanLoadDefeatRide)
            {
                SetState(GameState.Cutscene);
                StartCoroutine(LeaveForDefeatRide());
                return;
            }
            OpenEncounterResults(GameState.Defeat, runLost);
        }

        private void OpenEncounterResults(GameState state, bool fullSetSummary)
        {
            ShowFullSetSummary = fullSetSummary;
            _ready.Clear();
            _confirmReleased.Clear();
            _awardInspectionSteps.Clear();
            _awardInspectionNavigationHeld.Clear();
            _awardInspectionReleased.Clear();
            _awardInspectionConsumed.Clear();
            _readyOpensAt = Time.time + flow.results.defeatReadyDelay;
            SetState(state);
        }

        private bool CanLoadDefeatRide => flow != null && !string.IsNullOrEmpty(flow.defeatRideScene)
            && Application.CanStreamedLevelBeLoaded(flow.defeatRideScene);

        // the lost fight stays on screen for a moment, fades to black, then the ride scene replaces this one. The scene
        // change silences the arena (SoundCue.BeginSceneTransition); the ride scene's GameManager takes it from there.
        private IEnumerator LeaveForDefeatRide()
        {
            _leavingForRide = true;
            yield return new WaitForSecondsRealtime(flow.defeatRideHoldSeconds);
            var panel = flow.transitions != null ? flow.transitions.scenePanelSettings : null;
            var fade = panel != null ? SceneFadeToBlack.Play(panel, flow.defeatRideFadeSeconds) : null;
            while (fade != null && !fade.IsBlack) yield return null;

            _leavingForRide = false;
            LoadScene(flow.defeatRideScene, wipe: fade == null);
            if (_loading) yield break;
            if (fade != null) fade.Remove();
            OpenEncounterResults(GameState.Defeat, Mode == GameMode.FullSet);
        }

        /// <summary>
        /// The defeat ride scene calls this when its ride has faded to black. A lost Full Set run opens its summary
        /// here (true); the F1 debug ride from Band Practice has no run to sum up and goes back to the lobby (false).
        /// </summary>
        internal bool FinishDefeatRide()
        {
            if (Mode != GameMode.FullSet)
            {
                ReturnToLobby();
                return false;
            }

            // ready-up reads Special, so players get their input back; they stay frozen (disabled) and out of view.
            foreach (var player in Players)
                if (player != null && player.TryGetComponent(out PlayerInput input)) input.ActivateInput();
            OpenEncounterResults(GameState.Defeat, fullSetSummary: true);
            return true;
        }

        /// <summary>Continue through the victory zone or execute the unanimously selected results action.</summary>
        public void Continue()
        {
            if (UsesResultReadyUp)
            {
                if (PlayerCount == 0 || ReadyCount < PlayerCount || _awardInspectionSteps.Count > 0) return;
                if (SummaryLeadsToEndChoice)
                {
                    // after the ending's summary, the end screen asks Main Menu or Lobby.
                    ShowFullSetSummary = false;
                    _ready.Clear();
                    _awardInspectionSteps.Clear();
                    finale.ShowEndChoice();
                    return;
                }
                ReturnToLobby();
            }
            else if (VictoryLeadsToFullSetSummary) ContinueCompletedFullSet();
            else if (State == GameState.Victory) LoadNext();
        }

        private void ContinueCompletedFullSet()
        {
            // the game's ending plays first (if this scene has one); the run summary follows "The End".
            if (finale != null && !_finaleStarted)
            {
                _finaleStarted = true;
                foreach (var player in Players)
                    if (player != null) player.enabled = false;
                SetState(GameState.Cutscene);
                finale.Play(this, OpenCompletedRunSummary);
                return;
            }
            OpenCompletedRunSummary();
        }

        private void OpenCompletedRunSummary()
        {
            ShowFullSetSummary = true;
            foreach (var player in Players)
                if (player != null) player.enabled = false;
            _readyOpensAt = Time.time + flow.results.defeatReadyDelay;
            FullSetSummaryOpened?.Invoke();
        }

        internal bool CanUseEncounterTesting => !_loading && !IsSceneLoading && (State == GameState.Lobby || IsEncounterScene);
        internal bool IsEncounterScene => State is GameState.Encounter or GameState.Victory or GameState.Defeat;

        internal string DebugEncounterLoadBlock
        {
            get
            {
                if (!CanUseEncounterTesting) return "Encounter testing is available in the lobby or an encounter.";
                if (Players.Count == 0) return "Join a player to load an encounter.";
                foreach (var player in Players)
                    if (player != null && player.Character == null)
                        return "Select an instrument for every joined player.";
                return null;
            }
        }

        internal void LoadDebugEncounter(string scenePath)
        {
            if (DebugEncounterLoadBlock == null && Application.CanStreamedLevelBeLoaded(scenePath))
                LoadScene(scenePath);
        }

        internal bool CanDebugLoseWithRide => State == GameState.Encounter && !_loading && !IsSceneLoading && CanLoadDefeatRide;

        /// <summary>
        /// Debug: down every player so the fight is lost the normal way, and play the bus ride in any mode
        /// (Band Practice then opens its retry vote over the ride's black screen). Only during a started fight:
        /// players can't go down during a boss intro.
        /// </summary>
        internal void DebugLoseWithRide()
        {
            if (!CanDebugLoseWithRide) return;
            _debugRideNext = true;
            foreach (var player in Players)
            {
                var health = player != null ? player.Health : null;
                if (health != null && !health.IsDowned) health.TakeDebugDamage(health.CurrentHealth);
            }
        }

        internal bool CanDebugPlayEnding => finale != null && !_finaleStarted && !_loading && !IsSceneLoading
            && State is GameState.Encounter or GameState.Victory;

        /// <summary>
        /// Debug: play the game's ending without finishing a Full Set. In the finale scene it wins the fight
        /// on the spot; elsewhere it loads <paramref name="finaleScenePath"/> and starts once that fight begins.
        /// </summary>
        internal void DebugPlayEnding(string finaleScenePath)
        {
            if (CanDebugPlayEnding)
            {
                StartDebugEnding();
                return;
            }
            if (DebugEncounterLoadBlock != null || !Application.CanStreamedLevelBeLoaded(finaleScenePath)) return;
            _debugEndingPending = true;
            LoadScene(finaleScenePath);
        }

        private void StartDebugEnding()
        {
            _debugEndingPending = false;
            if (State == GameState.Encounter) EndEncounter(true);
            ContinueCompletedFullSet();
        }

        internal void RestartDebugEncounter()
        {
            if (IsEncounterScene) LoadDebugEncounter(SceneManager.GetActiveScene().path);
        }

        public void TogglePauseMenu()
        {
            if (_loading || IsSceneLoading || IsTutorialPromptOpen || _leavingForRide) return;
            if (lobbyTutorial && lobbyTutorial.IsRunning)
            {
                TryOpenTutorialPrompt(skipVote: true);
                return;
            }
            if (!pauseMenu) return;
            IsGamePaused = !IsGamePaused;
            if (pauseMenu.TryGetComponent(out PauseMenu presentation))
            {
                if (!IsGamePaused) presentation.Close();
                else if (pauseMenu.activeSelf) presentation.Open();
                else pauseMenu.SetActive(true);
            }
            else pauseMenu.SetActive(IsGamePaused);
            Time.timeScale = IsGamePaused ? 0f : _cinematicTimeScale;
            AudioListener.pause = IsGamePaused;
            var inputType = IsGamePaused ? "UI" : "Player";
            foreach (var player in PlayerInput.all)
                player.SwitchCurrentActionMap(inputType);
            if (UsesResultReadyUp) _confirmReleased.Clear();
        }

        internal void SetCinematicTimeScale(float scale)
        {
            if (_loading) return;
            _cinematicTimeScale = scale;
            if (!IsGamePaused) Time.timeScale = scale;
        }

        // wipe: false when the screen is already covered (the fade to black before the defeat ride).
        private void LoadScene(string sceneName, bool wipe = true)
        {
            if (_loading || IsSceneLoading || string.IsNullOrEmpty(sceneName)) return;
            if (IsTutorialPromptOpen) CloseTutorialPrompt();
            else if (IsGamePaused) TogglePauseMenu();
            if (_cinematicTimeScale != 1f) SetCinematicTimeScale(1f);
            _loading = LoadSceneAsync(sceneName, wipe && flow != null ? flow.transitions : null);
        }

        internal static bool LoadSceneAsync(string sceneName, CrescendoTransitionTuning transitions = null)
        {
            if (IsSceneLoading || string.IsNullOrEmpty(sceneName)) return false;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"Cannot load '{sceneName}': check the enabled build scenes.");
                return false;
            }

            IsSceneLoading = true;
            _wipeActive = SceneHalftoneWipe.CanPlay(transitions);
            _timeScaleBeforeLoad = Time.timeScale;
            Time.timeScale = 0f;
            SoundCue.BeginSceneTransition();

            if (PlayerInputManager.instance != null) PlayerInputManager.instance.DisableJoining();

            // copy: PlayerInput.all can change while we iterate. Players stay frozen until the next
            // scene's EncounterManager (or LobbyManager) gives them control again.
            foreach (var playerInput in new List<PlayerInput>(PlayerInput.all))
            {
                playerInput.DeactivateInput();
                if (playerInput.TryGetComponent(out Player player)) player.enabled = false;
                DontDestroyOnLoad(playerInput.transform.root.gameObject);
            }

            // Freeze the arena during loading
            // Restore time before the next scene starts
            SceneManager.sceneLoaded += FinishSceneLoad;
            try
            {
                if (_wipeActive) SceneHalftoneWipe.Play(sceneName, transitions, FinishWipe);
                else SceneManager.LoadSceneAsync(sceneName);
            }
            catch
            {
                FinishWipe(false);
                throw;
            }
            return true;
        }

        internal void ResetPlayers()
        {
            foreach (var player in Players)
                if (player != null) player.ResetForEncounter();
        }

        private void SetState(GameState next)
        {
            if (State == next) return;
            var previous = State;
            State = next;
            StateChanged?.Invoke(previous, next);
        }

        internal bool TryOpenTutorialPrompt(bool skipVote = false)
        {
            if (State != GameState.Lobby || IsGamePaused || _loading || IsSceneLoading) return false;
            if (skipVote ? !lobbyTutorial || !lobbyTutorial.IsRunning || PlayerCount == 0 : _tutorialPromptShown || PlayerCount < 2)
                return false;

            if (!skipVote && GameplaySettings.SkipTutorialPrompt)
            {
                _tutorialPromptShown = true;
                StartRun();
                return true;
            }

            if (!tutorialPromptMenu) return false;
            if (tutorialPromptMenu.activeSelf) tutorialPromptMenu.SetActive(false);
            IsTutorialSkipVote = skipVote;
            if (skipVote) lobbyTutorial.SetVoteOpen(true);
            _tutorialPromptShown = true;
            _tutorialPromptOpen = true;
            IsGamePaused = true;

            tutorialPromptMenu.SetActive(true);

            Time.timeScale = 0f;
            foreach (var player in PlayerInput.all)
                player.SwitchCurrentActionMap("UI");

            return true;
        }

        private void CloseTutorialPrompt()
        {
            if (!tutorialPromptMenu || !_tutorialPromptOpen) return;
            _tutorialPromptOpen = false;
            IsGamePaused = false;

            if (tutorialPromptMenu.TryGetComponent(out TutorialPrompt presentation))
                presentation.Close();               
            else
                tutorialPromptMenu.SetActive(false);

            Time.timeScale = _cinematicTimeScale;
            var inputType = "Player";
            foreach (var player in PlayerInput.all)
                player.SwitchCurrentActionMap(inputType);
            if (IsTutorialSkipVote && lobbyTutorial) lobbyTutorial.SetVoteOpen(false);
            IsTutorialSkipVote = false;
        }

        public void SkipTutorial()
        {
            if (!_tutorialPromptOpen) return;
            var skipRunningTutorial = IsTutorialSkipVote;
            CloseTutorialPrompt();
            if (skipRunningTutorial && lobbyTutorial) lobbyTutorial.Skip();
            else StartRun();
        }

        public void StartTutorial()
        {
            if (!_tutorialPromptOpen) return;
            var resumeTutorial = IsTutorialSkipVote;
            CloseTutorialPrompt();
            if (!resumeTutorial) TutorialAccepted?.Invoke();
        }
    }
}
