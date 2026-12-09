namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// The lobby's character-select area (the ring at the house). A ready (spawned) player who stands inside
    /// it for a short countdown goes back to character select and can pick again or keep their character.
    /// Leaving the ring cancels the countdown. Players re-spawn at their own lobby spawn point (LobbyManager),
    /// never inside the ring. After a player finishes selecting, the ring ignores them until they have stepped
    /// out of it and the re-select cooldown in <see cref="LobbyTuning"/> has passed.
    /// </summary>
    public sealed class UnreadyZone : MonoBehaviour
    {
        private const int RingSegments = 64;

        [SerializeField] private LobbyManager lobby;
        [SerializeField] private LobbyTuning tuning;
        [Tooltip("Radius of the zone on the floor, centred on this transform.")]
        [SerializeField, Min(0.1f)] private float radius = 0.75f;
        [Tooltip("Height of the ring above the floor; raise it when the ring sits on a floor that is above y = 0.")]
        [SerializeField, Min(0f)] private float ringHeight = 0.02f;
        [SerializeField] private LineRenderer ring;
        [Tooltip("Disabled screen-space Text cloned once per player for the over-head countdown.")]
        [SerializeField] private Text countdownTemplate;
        [Tooltip("Optional screen-space Text kept above the ring, e.g. CHANGE CLASS.")]
        [SerializeField] private Text zoneLabel;
        [Tooltip("World height above the ring's far edge where the zone label sits.")]
        [SerializeField] private float zoneLabelHeight = 0.8f;

        // keyed by player index: choosing a character swaps the player's PlayerCharacterSelect for a new instance.
        private readonly Dictionary<int, float> _elapsed = new();
        private readonly Dictionary<int, Text> _labels = new();
        private readonly Dictionary<int, float> _cooldownUntil = new();
        private readonly HashSet<int> _selecting = new();
        private readonly HashSet<int> _mustExit = new();
        private readonly List<PlayerCharacterSelect> _scratch = new();
        private readonly List<int> _staleIndices = new();
        private Camera _camera;

        private void Awake()
        {
            BuildRing();
            if (countdownTemplate) countdownTemplate.gameObject.SetActive(false);
        }

        private void OnValidate() => BuildRing();

        private void OnDisable()
        {
            foreach (var label in _labels.Values)
                if (label) Destroy(label.gameObject);
            _labels.Clear();
            _elapsed.Clear();
            if (zoneLabel) zoneLabel.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (lobby == null || tuning == null) return;
            var settings = tuning.unready;

            _scratch.Clear();
            _scratch.AddRange(lobby.Players);
            foreach (var player in _scratch)
            {
                if (player == null) continue;
                var index = player.PlayerIndex;

                if (player.State == PlayerCharacterSelect.SelectState.Selecting)
                {
                    _selecting.Add(index);
                    StopCountdown(index);
                    continue;
                }

                // just finished selecting: wait out the cooldown and make them leave the ring before it can trigger again.
                if (_selecting.Remove(index))
                {
                    _cooldownUntil[index] = Time.time + settings.reselectCooldownSeconds;
                    _mustExit.Add(index);
                }

                if (!player.IsSpawned) { StopCountdown(index); continue; }

                if (!Contains(player.transform.position))
                {
                    _mustExit.Remove(index);
                    StopCountdown(index);
                    continue;
                }

                if (_mustExit.Contains(index)
                    || (_cooldownUntil.TryGetValue(index, out var readyAt) && Time.time < readyAt))
                {
                    StopCountdown(index);
                    continue;
                }

                _elapsed.TryGetValue(index, out var elapsed);
                elapsed += Time.deltaTime;
                _elapsed[index] = elapsed;
                var remaining = settings.countdownSeconds - elapsed;

                if (remaining <= 0f)
                {
                    StopCountdown(index);
                    player.ReturnToSelection();
                    continue;
                }

                ShowLabel(player, index, Mathf.CeilToInt(remaining).ToString(), settings);
            }

            // drop state for players who left the lobby.
            _staleIndices.Clear();
            CollectStale(_labels.Keys);
            CollectStale(_selecting);
            CollectStale(_mustExit);
            CollectStale(_cooldownUntil.Keys);
            foreach (var index in _staleIndices)
            {
                StopCountdown(index);
                _selecting.Remove(index);
                _mustExit.Remove(index);
                _cooldownUntil.Remove(index);
            }
        }

        private void LateUpdate()
        {
            if (zoneLabel == null) return;
            var visible = lobby != null && lobby.Players.Count > 0;
            if (zoneLabel.gameObject.activeSelf != visible) zoneLabel.gameObject.SetActive(visible);
            if (!visible) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            var away = Vector3.ProjectOnPlane(_camera.transform.up, Vector3.up);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
            zoneLabel.transform.position = _camera.WorldToScreenPoint(
                transform.position + away.normalized * radius + Vector3.up * zoneLabelHeight);
        }

        private void CollectStale(IEnumerable<int> indices)
        {
            foreach (var index in indices)
                if (!IsInLobby(index) && !_staleIndices.Contains(index)) _staleIndices.Add(index);
        }

        private bool IsInLobby(int playerIndex)
        {
            foreach (var joined in lobby.Players)
                if (joined != null && joined.PlayerIndex == playerIndex) return true;
            return false;
        }

        public bool Contains(Vector3 worldPosition)
        {
            var offset = worldPosition - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        private void ShowLabel(PlayerCharacterSelect player, int index, string text, LobbyTuning.UnreadySettings settings)
        {
            if (!countdownTemplate) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            if (!_labels.TryGetValue(index, out var label) || label == null)
            {
                label = Instantiate(countdownTemplate, countdownTemplate.transform.parent);
                label.name = $"Unready countdown P{index + 1}";
                _labels[index] = label;
            }

            label.gameObject.SetActive(true);
            label.color = settings.labelColor;
            if (label.text != text) label.text = text;
            label.transform.position = _camera.WorldToScreenPoint(player.transform.position + Vector3.up * settings.labelHeight);
        }

        private void StopCountdown(int index)
        {
            _elapsed.Remove(index);
            if (_labels.TryGetValue(index, out var label))
            {
                if (label != null) Destroy(label.gameObject);
                _labels.Remove(index);
            }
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
            Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.8f);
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
