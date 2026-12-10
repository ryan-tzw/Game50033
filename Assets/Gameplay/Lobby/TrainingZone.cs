namespace Game50033
{
    using System;
    using UnityEngine;

    public sealed class TrainingZone : MonoBehaviour
    {
        [SerializeField] private LobbyManager lobby;
        [SerializeField] private bool dashOnly;
        [Tooltip("Radius of the circle on the floor, centred on this transform.")]
        [SerializeField, Min(0.1f)] private float radius = 1.35f;
        [SerializeField] private LobbyTuning tuning;
        [SerializeField] private Material auroraMaterial;
        [SerializeField, Min(0f)] private float floorHeight = 0.12f;

        private LobbyZoneAurora _aurora;
        public event Action PlayersEntered;
        internal event Action<float, float> ProgressChanged;

        private int _lastInside = -1;
        private int _lastTotal = -1;

        private void OnEnable()
        {
            _lastInside = -1;
            if (_aurora == null && tuning && auroraMaterial)
                _aurora = LobbyZoneAurora.CreateTrainingMarker(this, tuning, auroraMaterial, radius, floorHeight);
            if (_aurora) _aurora.OpenTrainingMarker();
        }

        private void OnDisable()
        {
            if (_aurora) _aurora.CloseTrainingMarker(false);
        }

        private void OnDestroy()
        {
            if (_aurora) Destroy(_aurora.gameObject);
        }

        // a dash only ring starts checking for everyone inside
        internal void BeginGather()
        {
            dashOnly = false;
            _lastInside = -1;
        }

        internal int RequiredPlayers => lobby != null ? lobby.Players.Count : 0;
        internal int PlayersInside => CountSpawnedPlayersInside();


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

            if (!lobby.AllPlayersSpawned || inside != total) return;

            if (_aurora) _aurora.CloseTrainingMarker(true);
            gameObject.SetActive(false);
            PlayersEntered?.Invoke();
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
