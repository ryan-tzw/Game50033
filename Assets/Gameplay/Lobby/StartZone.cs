namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// The lobby's exit circle. When every joined player has picked a character and is standing inside it,
    /// counts down and then starts the game. Leaving the circle (or a new player joining, or anyone going back to
    /// character select) cancels the countdown.
    /// </summary>
    public sealed class StartZone : MonoBehaviour
    {
        [SerializeField] private LobbyManager lobby;
        [SerializeField] private StartGameSequence startSequence;
        [SerializeField] private LobbyTuning tuning;
        [SerializeField] private LobbyAudio lobbyAudio;
        [Tooltip("Radius of the circle on the floor, centred on this transform.")]
        [SerializeField, Min(0.1f)] private float radius = 1.35f;
        private float _remaining;
        private bool _counting;
        private bool _started;
        private int _lastTick;

        public bool IsCountingDown => _counting;
        internal bool HasStarted => _started;
        internal float CountdownProgress => _started ? 1f : _counting
            ? Mathf.Clamp01(1f - _remaining / Mathf.Max(.001f, CountdownSeconds)) : 0f;
        internal float Radius => radius;
        internal float CountdownSeconds => tuning ? tuning.tutorialReadySeconds : 3f;
        internal int JoinedCount { get; private set; }
        internal int SpawnedMask { get; private set; }
        internal int InsideMask { get; private set; }

        private void Update()
        {
            if (_started || !lobby || !startSequence) return;

            var total = lobby.Players.Count;
            var inside = UpdateReadiness();
            // a player who is still choosing a character (including one who went back to the house) is not spawned.
            var everyoneSpawned = lobby.AllPlayersSpawned;
            var everyoneReady = total >= 2 && everyoneSpawned && inside == total;

            if (!everyoneReady)
            {
                _counting = false;
                _lastTick = 0;
                return;
            }

            if (!startSequence.CanOpenTutorialChoice) return;

            if (!_counting)
            {
                _counting = true;
                _remaining = CountdownSeconds;
            }

            _remaining -= Time.deltaTime;
            var shownSecond = Mathf.Max(1, Mathf.CeilToInt(_remaining));
            if (shownSecond != _lastTick)
            {
                _lastTick = shownSecond;
                lobbyAudio?.PlayCountdownTick();
            }

            if (_remaining > 0f || !startSequence.Begin()) return;

            _started = true;
            _counting = false;
            lobby.LockSelection();
        }

        private int UpdateReadiness()
        {
            JoinedCount = SpawnedMask = InsideMask = 0;
            var inside = 0;
            foreach (var player in lobby.Players)
            {
                int bit = 1 << JoinedCount++;
                if (player == null || !player.IsSpawned) continue;
                SpawnedMask |= bit;
                if (!Contains(player.transform.position)) continue;
                InsideMask |= bit;
                inside++;
            }
            return inside;
        }

        public bool Contains(Vector3 worldPosition)
        {
            var offset = worldPosition - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.35f, 0.8f);
            const int segments = 40;
            for (var i = 0; i < segments; i++)
            {
                var a = Quaternion.AngleAxis(360f * i / segments, Vector3.up) * Vector3.forward * radius;
                var b = Quaternion.AngleAxis(360f * (i + 1) / segments, Vector3.up) * Vector3.forward * radius;
                Gizmos.DrawLine(transform.position + a, transform.position + b);
            }
        }
    }
}
