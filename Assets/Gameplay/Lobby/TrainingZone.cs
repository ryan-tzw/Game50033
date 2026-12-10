namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed class TrainingZone : MonoBehaviour
    {
        private const int RingSegments = 64;

        [SerializeField] private LobbyManager lobby;
        [SerializeField] private bool dashOnly;
        [Tooltip("Radius of the circle on the floor, centred on this transform.")]
        [SerializeField, Min(0.1f)] private float radius = 1.35f;
        [Tooltip("Floor ring drawn around the circle.")]
        [SerializeField] private LineRenderer ring;
        [Tooltip("Height of the ring above the floor, so paving and grass don't cover it.")]
        [SerializeField, Min(0f)] private float ringHeight = 0.12f;
        [Tooltip("Ring colour while everyone is inside and the countdown runs. Idle colour comes from the ring's material.")]
        [SerializeField] private Color readyColor = new Color(0.45f, 1f, 0.55f, 1f);
        [Tooltip("Screen-space label kept above the circle: what to do, how many are in, then the countdown.")]
        [SerializeField] private Text statusLabel;
        [Tooltip("World height above the circle's far edge where the label sits, so it reads above the ring from the angled camera.")]
        [SerializeField] private float labelHeight = 0.8f;

        private Camera _camera;
        private MaterialPropertyBlock _ringBlock;
        private bool _ringLit;
        public event Action PlayersEntered;
        internal event Action<float, float> ProgressChanged;

        private int _lastInside = -1;
        private int _lastTotal = -1;

        private void OnEnable() => _lastInside = -1;

        // a dash only ring starts checking for everyone inside
        internal void BeginGather()
        {
            dashOnly = false;
            _lastInside = -1;
        }

        internal int RequiredPlayers => lobby != null ? lobby.Players.Count : 0;
        internal int PlayersInside => CountSpawnedPlayersInside();


        private void Awake() => BuildRing();

        private void OnValidate() => BuildRing();

        private void Update()
        {
            if (lobby == null || dashOnly) return;

            var total = RequiredPlayers;
            var inside = PlayersInside;
            if (inside != _lastInside || total != _lastTotal)
            {
                _lastInside = inside;
                _lastTotal = total;
                ProgressChanged?.Invoke(inside, total);
            }

            var everyoneSpawned = lobby.AllPlayersSpawned;
            var everyoneReady = everyoneSpawned && inside == total;

            if (!everyoneReady)
            {
                SetRingLit(false);
                SetStatus(total == 0 ? string.Empty
                    : $"Gather here!  {inside}/{total}");
                return;
            }

            SetRingLit(true);
            SetStatus("");
            gameObject.SetActive(false);
            PlayersEntered?.Invoke();

        }

        private void LateUpdate()
        {
            if (statusLabel == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            // far edge of the circle as the camera sees it, so the text never lands on the ring.
            var away = Vector3.ProjectOnPlane(_camera.transform.up, Vector3.up);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
            var anchor = transform.position + away.normalized * radius + Vector3.up * labelHeight;
            var screen = _camera.WorldToScreenPoint(anchor);
            // the circle can sit near the screen edge: keep the whole text on screen.
            var scale = statusLabel.canvas != null ? statusLabel.canvas.scaleFactor : 1f;
            var half = statusLabel.preferredWidth * scale * 0.5f + 16f;
            screen.x = Mathf.Clamp(screen.x, half, Mathf.Max(half, _camera.pixelWidth - half));
            statusLabel.transform.position = screen;
        }

        private int CountSpawnedPlayersInside()
        {
            var count = 0;
            foreach (var player in lobby.Players)
            {
                if (player != null && player.IsSpawned && Contains(player.transform.position)) count++;
            }
            return count;
        }

        public bool Contains(Vector3 worldPosition)
        {
            var offset = worldPosition - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        private void SetStatus(string text)
        {
            if (statusLabel && statusLabel.text != text) statusLabel.text = text;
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
