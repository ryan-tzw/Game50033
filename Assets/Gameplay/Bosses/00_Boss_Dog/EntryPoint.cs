using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game50033
{
    public class EntryPoint : MonoBehaviour
    {
        [SerializeField] private BaseBoss bossPrefab;
        [SerializeField] private BossIntroTuning tuning;
        [SerializeField] private CameraMovement _camera;
        [SerializeField] private BoxCollider arenaCollider;
        [SerializeField] private Transform arenaSpawnPosition;
        [Tooltip("Starting line used during the reveal if the party is spread too far to arrive together.")]
        [SerializeField] private Transform walkInStaging;
        [Tooltip("Entrance props temporarily hidden during the walk-in.")]
        [SerializeField] private GameObject[] entranceObstacles = System.Array.Empty<GameObject>();
        [SerializeField] private Vector3 cameraLockCoordinates;

        private GameSession _session;
        private EncounterManager _encounter;
        private IReadOnlyList<Player> _suppliedPlayers;
        public IReadOnlyList<Player> Players => _suppliedPlayers
            ?? (_session != null ? _session.LivingPlayers : System.Array.Empty<Player>());

        private readonly List<Player> _lockedPlayers = new();
        private readonly List<GameObject> _hiddenObstacles = new();
        private bool _triggered;
        private bool _waitingForArenaView;
        private bool _entrancePrepared;
        private bool _walkingIn;
        private float WalkSpeedLimit => Mathf.Max(0.1f, tuning.walkSpeed);
        private float TargetWalkDuration => Mathf.Max(0.1f, tuning.WalkTiming.entranceWalkDuration);

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            _encounter = FindFirstObjectByType<EncounterManager>();
        }

        private void OnEnable()
        {
            _camera.FocusReached += BeginWalkIn;
            _camera.FocusFinished += HandleArenaViewReady;
        }

        private void OnDisable()
        {
            _camera.FocusReached -= BeginWalkIn;
            _camera.FocusFinished -= HandleArenaViewReady;
            StopAllCoroutines();
            _camera.CancelBossReveal();
            if (_encounter) _encounter.EndIntroProtection();
            RestoreEntrance();
            ReleasePlayers();
        }

        private void OnTriggerEnter(Collider other)
        {
            // Ignore projectiles and props
            if (_triggered || other.GetComponentInParent<Player>() == null || _session == null) return;
            _triggered = true;

            foreach (var player in _session.Players)
            {
                if (player == null || !player.gameObject.activeInHierarchy) continue;
                player.SetControlsLocked(true);
                _lockedPlayers.Add(player);
            }
            _camera.HoldAt(cameraLockCoordinates);
            _waitingForArenaView = true;
            var reveal = tuning.intros[1];
            if (_encounter) _encounter.BeginIntroProtection();
            bossPrefab.PlayIntro();
            _camera.FocusOnBoss(bossPrefab.transform, reveal.panTime, reveal.focusTime, _encounter?.CreateBossReveal(bossPrefab));
        }

        private void HandleArenaViewReady()
        {
            if (!_waitingForArenaView) return;
            BeginWalkIn();
            _waitingForArenaView = false;
        }

        private void BeginWalkIn()
        {
            if (!_waitingForArenaView || _walkingIn) return;
            _walkingIn = true;
            PrepareEntrance();
            StagePartyIfNeeded();
            StartCoroutine(WalkAllPlayers());
        }

        private void PrepareEntrance()
        {
            if (!_waitingForArenaView || _entrancePrepared) return;
            _entrancePrepared = true;
            foreach (var obstacle in entranceObstacles)
            {
                if (obstacle == null || !obstacle.activeSelf) continue;
                _hiddenObstacles.Add(obstacle);
                obstacle.SetActive(false);
            }

            var axis = arenaSpawnPosition.forward;
            // Keep the approach order when assigning lanes
            _lockedPlayers.Sort((a, b) =>
            {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                var side = Vector3.Dot(a.transform.position, axis).CompareTo(Vector3.Dot(b.transform.position, axis));
                return side != 0 ? side : a.PlayerIndex.CompareTo(b.PlayerIndex);
            });
        }

        private void StagePartyIfNeeded()
        {
            if (walkInStaging == null) return;
            var reach = TargetWalkDuration * WalkSpeedLimit * GetTravelFactor(out _, out _);
            for (var i = 0; i < _lockedPlayers.Count; i++)
            {
                var player = _lockedPlayers[i];
                if (player == null || !player.gameObject.activeInHierarchy) continue;
                var offset = arenaSpawnPosition.position + LaneOffset(i) - player.transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= reach * reach) continue;

                // Restage the full row in separate lanes
                StageParty();
                return;
            }
        }

        private void StageParty()
        {
            for (var i = 0; i < _lockedPlayers.Count; i++)
            {
                var player = _lockedPlayers[i];
                if (player == null || !player.gameObject.activeInHierarchy) continue;
                var controller = player.GetComponent<CharacterController>();
                var wasEnabled = controller != null && controller.enabled;
                if (wasEnabled) controller.enabled = false;
                player.transform.position = walkInStaging.position + LaneOffset(i);
                if (wasEnabled) controller.enabled = true;
            }
        }

        private Vector3 LaneOffset(int index) =>
            arenaSpawnPosition.forward * ((index - (_lockedPlayers.Count - 1) * 0.5f) * tuning.playerSpacing);

        private void RestoreEntrance()
        {
            foreach (var obstacle in _hiddenObstacles)
                if (obstacle != null) obstacle.SetActive(true);
            _hiddenObstacles.Clear();
        }

        private IEnumerator WalkAllPlayers()
        {
            var arrived = 0;
            var count = _lockedPlayers.Count;
            for (var i = 0; i < count; i++)
            {
                var spot = arenaSpawnPosition.position + LaneOffset(i);
                StartCoroutine(WalkToSlot(_lockedPlayers[i], spot, () => arrived++));
            }
            yield return new WaitUntil(() => SoundCue.IsChangingScene || (arrived >= count && !_waitingForArenaView));
            if (SoundCue.IsChangingScene) yield break;

            RestoreEntrance();
            arenaCollider.gameObject.SetActive(true);
            ReleasePlayers();
            // BaseBoss starts on its own in test scenes without an encounter
            if (_encounter != null) _encounter.StartFight();
            gameObject.SetActive(false);
        }

        private IEnumerator WalkToSlot(Player player, Vector3 spot, System.Action onArrived)
        {
            if (player != null && player.gameObject.activeInHierarchy)
            {
                var offset = spot - player.transform.position;
                offset.y = 0f;
                var distance = offset.magnitude;
                if (distance > tuning.entranceArrivalDistance)
                    yield return WalkPlayer(player, spot, distance);
            }
            onArrived();
        }

        private IEnumerator WalkPlayer(Player player, Vector3 location, float distance)
        {
            var travelFactor = GetTravelFactor(out var easeIn, out var easeOut);
            var earliestArrival = distance / (WalkSpeedLimit * travelFactor);
            var duration = Mathf.Max(TargetWalkDuration, earliestArrival);
            var peakSpeed = distance / (duration * travelFactor);
            var elapsed = 0f;

            while (player != null && player.gameObject.activeInHierarchy)
            {
                var remaining = location - player.transform.position;
                remaining.y = 0f;
                var remainingDistance = remaining.magnitude;
                if (elapsed >= duration && remainingDistance <= tuning.entranceArrivalDistance) break;

                elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(elapsed / duration);
                var desiredDistance = distance * EntranceProgress(progress, easeIn, easeOut, travelFactor);
                var travelled = Mathf.Max(0f, distance - remainingDistance);
                // Cap each step after a collision
                var travel = Mathf.Min(Mathf.Max(0f, desiredDistance - travelled), peakSpeed * Time.deltaTime);
                player.Movement.MoveForEntrance(Vector3.ClampMagnitude(remaining, travel));
                yield return null;
            }
            if (player != null) player.Movement.StopEntrance();
        }

        private float GetTravelFactor(out float easeIn, out float easeOut)
        {
            var timing = tuning.WalkTiming;
            easeIn = Mathf.Clamp(timing.entranceEaseInFraction, 0.05f, 0.45f);
            easeOut = Mathf.Clamp(timing.entranceEaseFraction, 0.05f, 0.45f);
            // Each ramp averages half the top speed
            return 1f - (easeIn + easeOut) * 0.5f;
        }

        private static float EntranceProgress(float progress, float easeIn, float easeOut, float travelFactor)
        {
            if (progress < easeIn) return RampDistance(progress, easeIn) / travelFactor;
            if (progress > 1f - easeOut) return 1f - RampDistance(1f - progress, easeOut) / travelFactor;
            return (progress - easeIn * 0.5f) / travelFactor;
        }

        private static float RampDistance(float progress, float ease) =>
            0.5f * (progress - ease / Mathf.PI * Mathf.Sin(Mathf.PI * progress / ease));

        public void ReleasePlayers()
        {
            foreach (var player in _lockedPlayers)
                if (player != null)
                {
                    player.Movement.StopEntrance();
                    player.SetControlsLocked(false);
                }
            _lockedPlayers.Clear();
        }
    }
}
