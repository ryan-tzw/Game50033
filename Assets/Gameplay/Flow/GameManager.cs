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

        private GameSession _session;
        internal IReadOnlyList<Player> Players => _session != null ? _session.Players : Array.Empty<Player>();
        internal IReadOnlyDictionary<int, RunEncounterResult> RunResults => _session?.RunResults;
        private readonly HashSet<Player> _ready = new();
        private readonly HashSet<Player> _confirmReleased = new();
        private readonly HashSet<Player> _navigationHeld = new();
        private readonly Dictionary<Player, int> _awardInspectionSteps = new();
        private readonly HashSet<Player> _awardInspectionNavigationHeld = new();
        private readonly HashSet<Player> _awardInspectionReleased = new();
        private readonly HashSet<Player> _awardInspectionConsumed = new();
        private float _readyOpensAt;
        private bool _loading;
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
        internal bool CanChooseDefeatAction => State == GameState.Defeat && Mode == GameMode.BandPractice;
        internal DefeatAction SelectedDefeatAction { get; private set; }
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
        private bool _tutorialPromptOpen;
        private bool _tutorialPromptShown;
        public bool IsTutorialPromptOpen => _tutorialPromptOpen;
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
            if (UsesResultReadyUp)
            {
                _navigationHeld.Add(player);
                ReadyChanged?.Invoke();
            }
        }

        private void HandlePlayerUnregistered(Player player)
        {
            _ready.Remove(player);
            _confirmReleased.Remove(player);
            _navigationHeld.Remove(player);
            _awardInspectionSteps.Remove(player);
            _awardInspectionNavigationHeld.Remove(player);
            _awardInspectionReleased.Remove(player);
            if (UsesResultReadyUp) ReadyChanged?.Invoke();
        }

        private void Start()
        {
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
            if (IsTutorialPromptOpen) Debug.Log($"prompt open, timeScale = {Time.timeScale}");
            if (IsSceneLoading) return;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame))
            {
                TogglePauseMenu();
            }
            if (!CanReadResultsInput) return;

            var players = Players;
            if (ShowFullSetSummary) UpdateAwardInspection(players);
            var changedAction = false;
            if (CanChooseDefeatAction)
            {
                for (var i = 0; i < players.Count; i++)
                {
                    var player = players[i];
                    if (player == null || _awardInspectionConsumed.Contains(player)) continue;
                    var horizontal = player.ResultsNavigation.x;
                    if (Mathf.Abs(horizontal) < 0.35f) _navigationHeld.Remove(player);
                    if (Mathf.Abs(horizontal) >= 0.6f && _navigationHeld.Add(player) && !changedAction)
                        changedAction = SelectDefeatAction(horizontal < 0f ? DefeatAction.RetryEncounter : DefeatAction.BackToLobby);
                }
            }
            if (changedAction) return;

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
                _navigationHeld.Add(player);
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

        internal bool SelectDefeatAction(DefeatAction action)
        {
            if (!CanReadResultsInput || !CanChooseDefeatAction || SelectedDefeatAction == action) return false;
            SelectedDefeatAction = action;
            _ready.Clear();
            _confirmReleased.Clear();
            DefeatActionChanged?.Invoke();
            ReadyChanged?.Invoke();
            return true;
        }

        /// <summary>Lobby: start a run from the first run scene.</summary>
        public void StartRun()
        {
            if (State != GameState.Lobby) return;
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
            SetState(GameState.Encounter);
        }

        /// <summary>Called by the EncounterManager when the fight is decided.</summary>
        public void EndEncounter(bool victory)
        {
            if (State != GameState.Encounter) return;

            EncounterEnding?.Invoke(victory);
            ShowFullSetSummary = Mode == GameMode.FullSet && !victory;

            if (victory)
            {
                // everyone stands up and keeps moving, so they can walk to the ready circle.
                ResetPlayers();
            }
            else
            {
                // freeze players in place; input stays active so they can ready up.
                foreach (var player in Players)
                    if (player != null) player.enabled = false;
            }

            _ready.Clear();
            _confirmReleased.Clear();
            _navigationHeld.Clear();
            _awardInspectionSteps.Clear();
            _awardInspectionNavigationHeld.Clear();
            _awardInspectionReleased.Clear();
            _awardInspectionConsumed.Clear();
            foreach (var player in Players) if (player != null) _navigationHeld.Add(player);
            SelectedDefeatAction = !victory && Mode == GameMode.BandPractice ? DefeatAction.RetryEncounter : DefeatAction.BackToLobby;
            _readyOpensAt = Time.time + flow.results.defeatReadyDelay;
            SetState(victory ? GameState.Victory : GameState.Defeat);
        }

        /// <summary>Continue through the victory zone or execute the unanimously selected results action.</summary>
        public void Continue()
        {
            if (UsesResultReadyUp)
            {
                if (PlayerCount == 0 || ReadyCount < PlayerCount || _awardInspectionSteps.Count > 0) return;
                if (SelectedDefeatAction == DefeatAction.RetryEncounter) RetryEncounter();
                else ReturnToLobby();
            }
            else if (VictoryLeadsToFullSetSummary) ContinueCompletedFullSet();
            else if (State == GameState.Victory) LoadNext();
        }

        private void ContinueCompletedFullSet()
        {
            // Future finale cutscene entry point. The scene-local presenter can be replaced after
            // the cutscene because the completed run snapshots live on GameSession.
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

        internal void RestartDebugEncounter()
        {
            if (IsEncounterScene) LoadDebugEncounter(SceneManager.GetActiveScene().path);
        }

        public void TogglePauseMenu()
        {
            if (!pauseMenu || _loading || IsSceneLoading || IsTutorialPromptOpen) return;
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
            if (UsesResultReadyUp)
            {
                _confirmReleased.Clear();
                foreach (var player in Players) if (player != null) _navigationHeld.Add(player);
            }
        }

        internal void SetCinematicTimeScale(float scale)
        {
            if (_loading) return;
            _cinematicTimeScale = scale;
            if (!IsGamePaused) Time.timeScale = scale;
        }

        private void LoadScene(string sceneName)
        {
            if (_loading || IsSceneLoading || string.IsNullOrEmpty(sceneName)) return;
            if (IsTutorialPromptOpen) CloseTutorialPrompt();
            else if (IsGamePaused) TogglePauseMenu();
            if (_cinematicTimeScale != 1f) SetCinematicTimeScale(1f);
            _loading = LoadSceneAsync(sceneName, flow != null ? flow.transitions : null);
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

        public void OpenTutorialPrompt()
        {
            if (!tutorialPromptMenu || _tutorialPromptShown || IsGamePaused || _loading) return;

            // the scene wipe may still be running: wait for it instead of silently doing nothing
            if (IsSceneLoading)
            {
                StartCoroutine(OpenTutorialPromptWhenReady());
                return;
            }

            _tutorialPromptShown = true;
            _tutorialPromptOpen = true;
            IsGamePaused = true;

            tutorialPromptMenu.SetActive(true);

            Time.timeScale = 0f;
            var inputType = "UI";
            foreach (var player in PlayerInput.all)
                player.SwitchCurrentActionMap(inputType);
        }

        private IEnumerator OpenTutorialPromptWhenReady()
        {
            while (IsSceneLoading) yield return null;   // unscaled wait: yield return null still runs at timeScale 0
            OpenTutorialPrompt();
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
        }
        
        public void SkipTutorial()
        {
            CloseTutorialPrompt();
            StartRun();
        }

        public void StartTutorial()
        {
            CloseTutorialPrompt();
            TutorialAccepted?.Invoke();
        }
    }
}
