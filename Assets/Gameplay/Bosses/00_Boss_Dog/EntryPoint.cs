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
        [Tooltip("Points just outside and inside the gap")]
        [SerializeField] private Transform entranceApproach;
        [SerializeField] private Transform entranceExit;
        [SerializeField] private Vector3 cameraLockCoordinates;

        private GameSession _session;
        private EncounterManager _encounter;
        private IReadOnlyList<Player> _suppliedPlayers;
        public IReadOnlyList<Player> Players => _suppliedPlayers
            ?? (_session != null ? _session.LivingPlayers : System.Array.Empty<Player>());

        private readonly List<Player> _lockedPlayers = new();
        private bool _triggered;
        private bool _waitingForArenaView;

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            // the boss stays dormant until the encounter starts the fight, which this intro does when players reach their slots
            _encounter = FindFirstObjectByType<EncounterManager>();
        }

        private void OnEnable() => _camera.FocusFinished += HandleArenaViewReady;

        private void OnDisable()
        {
            _camera.FocusFinished -= HandleArenaViewReady;
            StopAllCoroutines();
            ReleasePlayers();
        }

        private void OnTriggerEnter(Collider other)
        {
            // Only player colliders can start the entrance
            if (_triggered || other.GetComponentInParent<Player>() == null || _session == null) return;
            _triggered = true;

            foreach (var player in _session.Players)
            {
                if (player == null || !player.gameObject.activeInHierarchy) continue;
                player.SetControlsLocked(true);
                _lockedPlayers.Add(player);
            }
            _lockedPlayers.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            // Keep the combat view fixed after the reveal
            _camera.HoldAt(cameraLockCoordinates);
            _waitingForArenaView = true;
            var reveal = tuning.intros[1];
            bossPrefab.PlayIntro();
            _camera.FocusOn(bossPrefab.transform, reveal.panTime, reveal.focusTime);
        }

        private void HandleArenaViewReady()
        {
            if (!_waitingForArenaView) return;
            _waitingForArenaView = false;
            StartCoroutine(WalkAllPlayers());
        }

        private IEnumerator WalkAllPlayers()
        {
            var arrived = 0;
            var count = _lockedPlayers.Count;
            var entryOrder = new List<Player>(_lockedPlayers);
            var useGap = entranceApproach != null && entranceExit != null;
            if (useGap)
            {
                // let the players nearest the gap go first so nobody blocks it
                var crossing = entranceExit.position - entranceApproach.position;
                crossing.y = 0f;
                entryOrder.Sort((a, b) =>
                {
                    var frontFirst = Vector3.Dot(b.transform.position, crossing)
                        .CompareTo(Vector3.Dot(a.transform.position, crossing));
                    if (frontFirst != 0) return frontFirst;
                    return (a.transform.position - entranceApproach.position).sqrMagnitude
                        .CompareTo((b.transform.position - entranceApproach.position).sqrMagnitude);
                });
            }
            foreach (var player in entryOrder)
            {
                var i = _lockedPlayers.IndexOf(player);
                var sideOffset = (i - (count - 1) / 2f) * tuning.playerSpacing;
                var spot = arenaSpawnPosition.position + arenaSpawnPosition.forward * sideOffset;
                var walk = WalkPlayerIntoArena(player, spot, () => arrived++);
                if (useGap) yield return walk;
                else StartCoroutine(walk);
            }
            yield return new WaitUntil(() => arrived >= count);

            ReleasePlayers();
            arenaCollider.gameObject.SetActive(true);
            // development scenes without an encounter start the boss on their own (BaseBoss.Start)
            if (_encounter != null) _encounter.StartFight();
            gameObject.SetActive(false);
        }

        private IEnumerator WalkPlayerIntoArena(Player player, Vector3 spot, System.Action onArrived)
        {
            if (player != null && entranceApproach != null && entranceExit != null)
            {
                var crossing = entranceExit.position - entranceApproach.position;
                crossing.y = 0f;
                if (crossing.sqrMagnitude > 0.0001f)
                {
                    var direction = crossing.normalized;
                    var fromApproach = player.transform.position - entranceApproach.position;
                    fromApproach.y = 0f;
                    var along = Vector3.Dot(fromApproach, direction);
                    var fenceEnd = crossing.magnitude;
                    if (arenaCollider != null)
                    {
                        // check the inside edge of the fence even when the collider is off
                        var fenceTransform = arenaCollider.transform;
                        var halfSize = arenaCollider.size * 0.5f;
                        var extent = Mathf.Abs(Vector3.Dot(fenceTransform.TransformVector(Vector3.right * halfSize.x), direction))
                            + Mathf.Abs(Vector3.Dot(fenceTransform.TransformVector(Vector3.up * halfSize.y), direction))
                            + Mathf.Abs(Vector3.Dot(fenceTransform.TransformVector(Vector3.forward * halfSize.z), direction));
                        fenceEnd = Vector3.Dot(fenceTransform.TransformPoint(arenaCollider.center)
                            - entranceApproach.position, direction) + extent;
                    }
                    if (along < fenceEnd)
                    {
                        // line up with the gap first so the outer players dont hit the fence
                        var aligned = entranceApproach.position + direction * along;
                        yield return WalkPlayer(player, aligned);
                        // catch up outside then slow down for the gap
                        if (along < 0f) yield return WalkPlayer(player, entranceApproach.position);
                        yield return WalkPlayer(player, entranceExit.position, useWalkSpeed: true);
                        // spread out before stepping into place so nobody walks into a teammate
                        var besideSlot = spot - direction * Vector3.Dot(spot - entranceExit.position, direction);
                        yield return WalkPlayer(player, besideSlot, useWalkSpeed: true);
                    }
                }
            }

            yield return WalkPlayer(player, spot,
                useWalkSpeed: entranceApproach != null && entranceExit != null);
            onArrived();
        }

        private IEnumerator WalkPlayer(Player player, Vector3 location, bool useWalkSpeed = false)
        {
            if (player == null) yield break;
            var remaining = location - player.transform.position;
            remaining.y = 0f;
            var walkSpeed = Mathf.Max(0.1f, tuning.walkSpeed);
            var distance = remaining.magnitude;
            var ease = Mathf.Clamp(tuning.entranceEaseFraction, 0.05f, 0.45f);
            var walkingDuration = distance / (walkSpeed * (1f - ease));
            // keep the time cap for catching up but walk the last bit at the same speed
            var duration = useWalkSpeed ? walkingDuration
                : Mathf.Min(Mathf.Max(0.1f, tuning.entranceWalkDuration), walkingDuration);
            var peakSpeed = duration > 0f ? distance / (duration * (1f - ease)) : 0f;
            var elapsed = 0f;

            while (player != null && player.gameObject.activeInHierarchy)
            {
                remaining = location - player.transform.position;
                remaining.y = 0f;
                if (remaining.magnitude <= tuning.entranceArrivalDistance) break;

                elapsed += Time.deltaTime;
                var progress = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
                var desiredDistance = distance * EntranceProgress(progress, ease);
                var travelled = Mathf.Max(0f, distance - remaining.magnitude);
                // Limit catch up after blocked movement to one step
                var travel = Mathf.Min(Mathf.Max(0f, desiredDistance - travelled), peakSpeed * Time.deltaTime);
                player.Movement.MoveForEntrance(Vector3.ClampMagnitude(remaining, travel));
                yield return null;
            }
            if (player != null) player.Movement.StopEntrance();
        }

        private static float EntranceProgress(float progress, float ease)
        {
            // Use cosine ramps for a smooth start and stop (else it'll look hella rigid and unnatural)
            if (progress > 1f - ease) return 1f - EntranceProgress(1f - progress, ease);
            if (progress < ease)
                return 0.5f * (progress - ease / Mathf.PI * Mathf.Sin(Mathf.PI * progress / ease)) / (1f - ease);
            return (progress - ease * 0.5f) / (1f - ease);
        }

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

// Previous entrance implementation
/*
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private IntroEntry playerEntry;
        private IntroEntry bossEntry;
        //private BossIntroEntry
        private GameSession _session;
        private IReadOnlyList<Player> _suppliedPlayers;
        public IReadOnlyList<Player> Players => _suppliedPlayers
      ?? (_session != null ? _session.LivingPlayers : System.Array.Empty<Player>());
        [SerializeField] private Transform arenaSpawnPosition;
        [SerializeField] private float spacing = 1.5f;
        [SerializeField] private float walkSpeed = 2f;
        [SerializeField] private float maxWalkTime = 5f;
        private string walkingParameter = "Moving";
        private readonly List<Player> _lockedPlayers = new();
        private float cutSceneTime = 10f;
        //[SerializeField] private bool releaseControls = true;

        //private List<BossIntroTuning> bossIntroTunings;
        //private float PanTime;
        //private float FocusTime => tuning != null ? tuning.focusTime : focusTime;
        //private float Spacing => tuning != null ? tuning.playerSpacing : spacing;

        private bool isTriggered = false;

        private readonly List<PlayerInput> _lockedInputs = new();
        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            if (tuning.intros.Count != 0)
            {
                playerEntry = tuning.intros[0];
                bossEntry = tuning.intros[1];
                cutSceneTime = playerEntry.panTime + playerEntry.focusTime + bossEntry.panTime + bossEntry.focusTime;
            }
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
                HoldCamera((bossPrefab.transform.position + arenaSpawnPosition.position) * 0.5f);

                //Intro player entering arena first
                FocusCamera(arenaSpawnPosition, playerEntry.panTime, playerEntry.focusTime);
                StartCoroutine(WalkAllPlayers());
                // frame the arena between player start and boss then stop following
                //if (tuning != null && tuning.holdCameraOnEncounter)
                //_camera.HoldAt((bossPrefab.transform.position + arenaSpawnPosition.position) * 0.5f);
                //_camera.FocusOn(bossPrefab.transform, PanTime, FocusTime);
                //foreach (var _player in Players)
                //{
                //    _player.Hitstop.Request(PanTime + FocusTime + 1);
                //}
            }
        }

        private void HoldCamera(Vector3 position)
        {
            _camera.HoldAt(position);
        }

        private void FocusCamera(Transform location, float panTime, float focusTime)
        {
            _camera.FocusOn(location.transform, panTime, focusTime);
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
            //TeleportAllPlayers();
            arenaCollider.gameObject.SetActive(true);
            bossPrefab.ReleaseEncounterStart();
        }

        //private void TeleportAllPlayers()
        //{
        //    for (int i = 0; i < Players.Count; i++)
        //    {
        //        Player _player = Players[i];
        //        float sideOffset = (i - (Players.Count - 1) / 2f) * spacing;
        //        Vector3 position = arenaSpawnPosition.position + arenaSpawnPosition.right * sideOffset;
        //        var controller = _player.GetComponent<CharacterController>();
        //        var controllerWasEnabled = controller != null && controller.enabled;
        //        if (controllerWasEnabled) controller.enabled = false;
        //        _player.transform.position = position;
        //        if (controllerWasEnabled) controller.enabled = true;
        //    }
        //}

        private IEnumerator WalkPlayer(Player player, Vector3 location, Action onArrived)
        {
            player.SetControlsLocked(true);
            _lockedPlayers.Add(player);
            //var input = player.GetComponent<PlayerInput>();
            //if (input != null)
            //{
            //    input.DeactivateInput();
            //    _lockedInputs.Add(input); ;
            //}
            //player.Hitstop.Request(cutSceneTime);
            //var movement = player.GetComponentInChildren<PlayerMovement>();
            //if (movement != null)
            //{
            //    movement.enabled = false;
            //    _lockedMovement.Add(movement);
            //}


            var controls = player.GetComponent<CharacterController>();
            var animator = player.GetComponentInChildren<Animator>();
            var sprite = player.GetComponentInChildren<SpriteRenderer>();
            int walkingId = Animator.StringToHash(walkingParameter);
            float timer = 0f;

            while (timer < maxWalkTime)
            {
                Vector3 toSpot = location - player.transform.position;
                toSpot.y = 0f;
                if (toSpot.magnitude < 0.05f) break;

                Vector3 step = Vector3.ClampMagnitude(toSpot, walkSpeed * Time.deltaTime);
                if (controls != null)
                {
                    controls.Move(step);
                }
                else
                {
                    player.transform.position += step;
                }
                //animator.Play("Moving");
                if (animator != null) animator.SetBool(walkingId, true);
                if (sprite != null && Mathf.Abs(step.x) > 0.001f) sprite.flipX = step.x < 0f;

                timer += Time.deltaTime;
                yield return null;
            }

            if (timer >= maxWalkTime)
            {
                if (controls != null) controls.enabled = false;
                player.transform.position = new Vector3(location.x, player.transform.position.y, location.z);
                if (controls != null) controls.enabled = true;
            }

            //animator.Play("Idle");
            if (animator != null) animator.SetBool(walkingId, false);
            onArrived?.Invoke();
        }

        private IEnumerator WalkAllPlayers()
        {
            if (_session == null || arenaSpawnPosition == null) yield break;

            var players = new List<Player>(_session.Players);
            int arrived = 0;

            for (int i = 0; i < players.Count; i++)
            {
                float sideOffset = (i - (players.Count - 1) / 2f) * spacing;
                Vector3 spot = arenaSpawnPosition.position + arenaSpawnPosition.forward * sideOffset;

                StartCoroutine(WalkPlayer(players[i], spot, () => arrived++));
            }

            yield return new WaitUntil(() => arrived >= players.Count);

            yield return WaitForBossIntro();

            ReleasePlayers();
        }

        private IEnumerator WaitForBossIntro()
        {
            FocusCamera(bossPrefab.transform, bossEntry.panTime, bossEntry.focusTime);
            bossPrefab.PlayIntro();
            yield return new WaitForSeconds(bossEntry.panTime + bossEntry.focusTime);
        }

        public void ReleasePlayers()
        {
            foreach (var player in _lockedPlayers)
                if (player != null) player.SetControlsLocked(false);
            _lockedPlayers.Clear();
        }
    }
}
*/
