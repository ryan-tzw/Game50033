using System.Collections.Generic;
using UnityEngine;

namespace Game50033
{
    public class EntryPoint : MonoBehaviour
    {
        [SerializeField] private BaseBoss bossPrefab;
        [SerializeField] private BossIntroTuning tuning;
        [SerializeField] private CameraMovement _camera;
        [SerializeField] private float panTime;
        [SerializeField] private float focusTime;
        [SerializeField] private BoxCollider arenaCollider;
        private GameSession _session;
        private IReadOnlyList<Player> _suppliedPlayers;
        public IReadOnlyList<Player> Players => _suppliedPlayers
      ?? (_session != null ? _session.LivingPlayers : System.Array.Empty<Player>());
        [SerializeField] private Transform arenaSpawnPosition;
        [SerializeField] private float spacing = 1.5f;

        private float PanTime => tuning != null ? tuning.panTime : panTime;
        private float FocusTime => tuning != null ? tuning.focusTime : focusTime;
        private float Spacing => tuning != null ? tuning.playerSpacing : spacing;

        private bool isTriggered = false;
        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            // only the boss paired with this camera intro waits for its cue.
            bossPrefab.DeferEncounterStart();
        }

        private void OnTriggerEnter(Collider other)
        {
            // Projectiles can cross this trigger before their owner reaches the arena, so return null such that projectile cannot trigger boss.
            if (other.GetComponentInParent<Player>() == null) return;

            if (!isTriggered)
            {
                isTriggered = true;
                // frame the arena between player start and boss then stop following
                if (tuning != null && tuning.holdCameraOnEncounter)
                    _camera.HoldAt((bossPrefab.transform.position + arenaSpawnPosition.position) * 0.5f);
                _camera.FocusOn(bossPrefab.transform, PanTime, FocusTime);
                foreach (var _player in Players)
                {
                    _player.Hitstop.Request(PanTime + FocusTime + 1);
                }
            }
        }

        private void OnEnable()
        {
            _camera.FocusFinished += HandleStartOfFight;
        }

        private void OnDisable()
        {
            _camera.FocusFinished -= HandleStartOfFight;
        }

        private void HandleStartOfFight()
        {
            gameObject.SetActive(false);
            TeleportAllPlayers();
            arenaCollider.gameObject.SetActive(true);
            bossPrefab.ReleaseEncounterStart();
        }

        private void TeleportAllPlayers()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                Player _player = Players[i];
                float sideOffset = (i - (Players.Count - 1) / 2f) * Spacing;
                Vector3 position = arenaSpawnPosition.position + arenaSpawnPosition.right * sideOffset;
                var controller = _player.GetComponent<CharacterController>();
                var controllerWasEnabled = controller != null && controller.enabled;
                if (controllerWasEnabled) controller.enabled = false;
                _player.transform.position = position;
                if (controllerWasEnabled) controller.enabled = true;
            }
        }
    }
}
