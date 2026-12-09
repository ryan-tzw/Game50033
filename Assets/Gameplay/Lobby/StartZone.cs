namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// The lobby's exit circle. When every joined player has picked a character and is standing inside it,
    /// counts down and then starts the game. Leaving the circle (or a new player joining, or anyone going back to
    /// character select) cancels the countdown. A floor ring marks the circle.
    /// </summary>
    public sealed class StartZone : MonoBehaviour
    {
        private const int RingSegments = 64;

        [SerializeField] private LobbyManager lobby;
        [SerializeField] private StartGameSequence startSequence;
        [Tooltip("Radius of the circle on the floor, centred on this transform.")]
        [SerializeField, Min(0.1f)] private float radius = 1.35f;
        [SerializeField, Min(0f)] private float countdownSeconds = 3f;
        [Tooltip("Floor ring drawn around the circle.")]
        [SerializeField] private LineRenderer ring;
        [Tooltip("Height of the ring above the floor, so paving and grass don't cover it.")]
        [SerializeField, Min(0f)] private float ringHeight = 0.12f;
        [Tooltip("Ring colour while everyone is inside and the countdown runs. Idle colour comes from the ring's material.")]
        [SerializeField] private Color readyColor = new Color(0.45f, 1f, 0.55f, 1f);
        private MaterialPropertyBlock _ringBlock;
        private bool _ringLit;
        private float _remaining;
        private bool _counting;
        private bool _started;
        private int _lastTick;

        public bool IsCountingDown => _counting;
        internal float Radius => radius;
        internal int JoinedCount { get; private set; }
        internal int SpawnedMask { get; private set; }
        internal int InsideMask { get; private set; }

        private void Awake() => BuildRing();

        private void OnValidate() => BuildRing();

        private void Update()
        {
            if (_started || lobby == null) return;

            var total = lobby.Players.Count;
            var inside = UpdateReadiness();
            // a player who is still choosing a character (including one who went back to the house) is not spawned.
            var everyoneSpawned = lobby.AllPlayersSpawned;
            var everyoneReady = everyoneSpawned && inside == total;

            if (!everyoneReady)
            {
                _counting = false;
                _lastTick = 0;
                SetRingLit(false);
                return;
            }

            if (!_counting)
            {
                _counting = true;
                _remaining = countdownSeconds;
            }

            _remaining -= Time.deltaTime;
            SetRingLit(true);
            var shownSecond = Mathf.Max(1, Mathf.CeilToInt(_remaining));
            if (shownSecond != _lastTick)
            {
                _lastTick = shownSecond;
                lobby.GetComponent<LobbyAudio>()?.PlayCountdownTick();
            }

            if (_remaining > 0f) return;

            _started = true;
            _counting = false;

            if (startSequence) 
            {
                startSequence.Begin();
                gameObject.SetActive(false);
            } 
            
            else Debug.LogError($"{nameof(StartZone)} has no {nameof(StartGameSequence)} assigned.", this);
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

        private void SetRingLit(bool lit)
        {
            if (!ring || lit == _ringLit) return;
            _ringLit = lit;
            if (!lit)
            {
                ring.SetPropertyBlock(null);
                return;
            }
            _ringBlock ??= new MaterialPropertyBlock();
            _ringBlock.SetColor("_BaseColor", readyColor);
            _ringBlock.SetColor("_Color", readyColor);
            ring.SetPropertyBlock(_ringBlock);
        }

        private void BuildRing()
        {
            if (ring == null) return;
            // skip when already built at this radius; rewriting on every reload would dirty the scene.
            if (ring.positionCount == RingSegments && !ring.useWorldSpace && ring.loop
                && Mathf.Abs(ring.GetPosition(0).x - radius) < 0.0001f
                && Mathf.Abs(ring.GetPosition(0).y - ringHeight) < 0.0001f) return;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = RingSegments;
            for (var i = 0; i < RingSegments; i++)
            {
                var angle = i * Mathf.PI * 2f / RingSegments;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, ringHeight, Mathf.Sin(angle) * radius));
            }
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
