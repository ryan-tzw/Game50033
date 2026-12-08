namespace Game50033
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public enum GameMode
    {
        BandPractice,
        FullSet,
    }

    internal readonly struct RunPlayerResult
    {
        public readonly int Slot;
        public readonly CharacterDefinition Character;
        public readonly EncounterAward? Award;

        public RunPlayerResult(int slot, CharacterDefinition character, EncounterAward? award)
        {
            Slot = slot;
            Character = character;
            Award = award;
        }
    }

    internal sealed class RunEncounterResult
    {
        public readonly int Index;
        public readonly string BossName;
        public readonly EncounterScore Score;
        public bool Victory => Score.Victory;
        public string Grade => Score.Grade;
        public float Duration => Score.Duration;
        public readonly IReadOnlyList<RunPlayerResult> Players;

        public RunEncounterResult(int index, string bossName, EncounterScore score, IReadOnlyList<RunPlayerResult> players)
        {
            Index = index;
            BossName = bossName;
            Score = score;
            Players = players;
        }
    }

    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private DebugMenu debugMenuPrefab;
        private DebugState _debug;
        public DebugState Debug => _debug ??= new DebugState(Players);

        private readonly List<Player> _players = new List<Player>();
        private IReadOnlyList<Player> _playersView;
        private LivingPlayerView _livingPlayers;
        private bool _initialized;
        private static GameMode? _modeBeforeSession;
        private readonly Dictionary<int, RunEncounterResult> _runResults = new();

        public GameMode Mode { get; private set; }
        internal IReadOnlyDictionary<int, RunEncounterResult> RunResults => _runResults;
        internal int NextFullSetEncounter { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearPendingMode() => _modeBeforeSession = null;

        internal static void SelectMode(GameMode mode)
        {
            // The story intro precedes the first lobby, which owns creation of the session root.
            var session = FindFirstObjectByType<GameSession>();
            if (session != null) session.SetMode(mode);
            else _modeBeforeSession = mode;
        }

        internal static void EndForMainMenu()
        {
            ClearPendingMode();
            var session = FindFirstObjectByType<GameSession>();
            if (session == null) return;

            session.gameObject.SetActive(false);
            Destroy(session.gameObject);
        }

        private void SetMode(GameMode mode)
        {
            Mode = mode;
            ClearRun();
        }

        internal void ClearRun()
        {
            _runResults.Clear();
            NextFullSetEncounter = 0;
        }

        internal void RecordFullSetEncounter(RunEncounterResult result)
        {
            if (Mode != GameMode.FullSet || result.Index < 0) return;
            _runResults[result.Index] = result;
            if (result.Index == NextFullSetEncounter && result.Victory) NextFullSetEncounter++;
        }

        internal bool HasRunAwardFor(int playerSlot)
        {
            foreach (var result in _runResults.Values)
                for (var i = 0; i < result.Players.Count; i++)
                    if (result.Players[i].Slot == playerSlot && result.Players[i].Award.HasValue) return true;
            return false;
        }

        public IReadOnlyList<Player> Players => _playersView ??= _players.AsReadOnly();
        public IReadOnlyList<Player> LivingPlayers => _livingPlayers ??= new LivingPlayerView(_players);

        public event Action<Player> PlayerRegistered;
        public event Action<Player> PlayerUnregistered;

        private void Awake()
        {
            // scene reloads may bring in another session prefab; keep the already-running session.
            foreach (var session in FindObjectsByType<GameSession>(FindObjectsSortMode.None))
            {
                if (session == this || !session._initialized) continue;

                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            _initialized = true;
            Mode = _modeBeforeSession ?? GameMode.BandPractice;
            ClearPendingMode();
            transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
            if (debugMenuPrefab != null) Instantiate(debugMenuPrefab, transform).Initialize(this);
        }

        public void RegisterPlayer(Player player)
        {
            if (player == null || _players.Contains(player)) return;

            if (player.Session != null) player.Session.UnregisterPlayer(player);
            _players.Add(player);
            player.Session = this;
            PlayerRegistered?.Invoke(player);
        }

        public void UnregisterPlayer(Player player)
        {
            if (!_players.Remove(player)) return;

            if (player != null && player.Session == this) player.Session = null;
            _debug?.ForgetPlayer(player);
            PlayerUnregistered?.Invoke(player);
        }

        // evaluate eligibility at read time so a death or revive is visible even between update loops.
        private sealed class LivingPlayerView : IReadOnlyList<Player>
        {
            private readonly IReadOnlyList<Player> _players;

            public LivingPlayerView(IReadOnlyList<Player> players) => _players = players;

            public int Count
            {
                get
                {
                    var count = 0;
                    for (var i = 0; i < _players.Count; i++)
                        if (IsEligible(_players[i])) count++;
                    return count;
                }
            }

            public Player this[int index]
            {
                get
                {
                    for (var i = 0; i < _players.Count; i++)
                    {
                        var player = _players[i];
                        if (IsEligible(player) && index-- == 0) return player;
                    }
                    throw new ArgumentOutOfRangeException(nameof(index));
                }
            }

            public IEnumerator<Player> GetEnumerator()
            {
                for (var i = 0; i < _players.Count; i++)
                {
                    var player = _players[i];
                    if (IsEligible(player)) yield return player;
                }
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            private static bool IsEligible(Player player) =>
                player != null && player.isActiveAndEnabled && player.Health != null && !player.Health.IsDowned;
        }

        private void OnDestroy()
        {
            foreach (var player in _players)
            {
                if (player != null && player.Session == this) player.Session = null;
            }

            _players.Clear();
        }
    }
}
