using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game50033
{
    [RequireComponent(typeof(EncounterManager))]
    internal sealed class Boss3ArenaIntro : MonoBehaviour
    {
        [SerializeField] private Boss3ArenaWallBuilder arena;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Boss3Tuning tuning;
        [SerializeField] private SceneMusic revealMusic;

        private Vector3 _gameplayPosition;
        private float _gameplaySize;
        private bool _running;
        private BossEncounterReveal _reveal;

        private void Awake() => GetComponent<EncounterManager>().SetIntro(CreateSequence);

        private IEnumerator CreateSequence(IReadOnlyList<Player> players)
        {
            if (isActiveAndEnabled && arena && arena.EntranceDoor && gameplayCamera && tuning
                && arena.TryGetGameplayEntrance(out var gameplayThreshold, out var gameplayInward))
            {
                var party = players.Where(player => player && player.gameObject.activeInHierarchy)
                    .OrderBy(player => player.PlayerIndex).ToArray();
                if (party.Length > 0) return WalkIn(party, gameplayThreshold, gameplayInward);
            }

            // direct scene testing can start the fight without an entrance shot.
            if (revealMusic) revealMusic.Apply();
            return null;
        }

        private IEnumerator WalkIn(Player[] party, Vector3 gameplayThreshold, Vector3 gameplayInward)
        {
            var door = arena.EntranceDoor;
            var threshold = door.transform.position;
            var inward = door.transform.forward;
            var alongWall = Vector3.Cross(Vector3.up, gameplayInward);
            var controllers = new CharacterController[party.Length];
            var lineup = new Vector3[party.Length];
            var nextWaypoint = new int[party.Length];
            var waypoints = new[]
            {
                threshold + inward * 0.45f,
                gameplayThreshold + gameplayInward * 0.45f
            };
            if (Vector3.Dot(waypoints[0] - gameplayThreshold, gameplayInward) < -0.45f)
            {
                waypoints = new[]
                {
                    waypoints[0],
                    gameplayThreshold - gameplayInward * 0.45f,
                    waypoints[1]
                };
            }

            _running = true;
            _gameplayPosition = gameplayCamera.transform.position;
            _gameplaySize = gameplayCamera.orthographicSize;
            var viewRight = gameplayCamera.transform.right;
            var viewUp = gameplayCamera.transform.up;
            var doorway = new Bounds(Project(threshold), Vector3.zero);
            var panel = door.transform.Find("Sliding Panel");
            if (panel && panel.TryGetComponent<MeshFilter>(out var panelMesh) && panelMesh.sharedMesh)
            {
                // Frame the opening at floor level, independent of the panel's slide and the frame's mitres.
                var size = panelMesh.sharedMesh.bounds.size;
                var across = door.transform.right * (size.x * Mathf.Abs(panel.lossyScale.x) * 0.5f);
                var top = Vector3.up * (size.y * Mathf.Abs(panel.lossyScale.y));
                doorway.Encapsulate(Project(threshold - across));
                doorway.Encapsulate(Project(threshold + across));
                doorway.Encapsulate(Project(threshold + top - across));
                doorway.Encapsulate(Project(threshold + top + across));
            }

            Vector3 Project(Vector3 point)
            {
                var relative = point - _gameplayPosition;
                return new Vector3(Vector3.Dot(relative, viewRight), Vector3.Dot(relative, viewUp), 0f);
            }

            void FrameParty()
            {
                var bounds = new Bounds();
                var hasPlayer = false;
                foreach (var controller in controllers)
                {
                    if (!controller) continue;
                    var feet = Project(controller.transform.position);
                    var head = feet + Vector3.up * controller.height * Mathf.Abs(controller.transform.lossyScale.y);
                    if (!hasPlayer) bounds = new Bounds(feet, Vector3.zero);
                    bounds.Encapsulate(feet);
                    bounds.Encapsulate(head);
                    hasPlayer = true;
                }
                if (!hasPlayer) return;

                var centre = bounds.center;
                bounds.Encapsulate(doorway);
                var halfWidth = Mathf.Max(centre.x - bounds.min.x, bounds.max.x - centre.x);
                var halfHeight = Mathf.Max(centre.y - bounds.min.y, bounds.max.y - centre.y);
                const float margin = 0.35f;
                gameplayCamera.transform.position = _gameplayPosition + viewRight * centre.x + viewUp * centre.y;
                gameplayCamera.orthographicSize = Mathf.Max(tuning.introCameraSize,
                    Mathf.Max(halfHeight + margin, (halfWidth + margin) / gameplayCamera.aspect));
            }

            door.Open();
            var walkDistance = 0f;
            for (var i = 0; i < party.Length; i++)
            {
                var player = party[i];
                player.GetComponent<PlayerInput>().DeactivateInput();
                player.enabled = false;
                var controller = controllers[i] = player.GetComponent<CharacterController>();
                var target = gameplayThreshold + gameplayInward * 1.45f
                    + alongWall * ((i - (party.Length - 1) * 0.5f) * tuning.introPlayerSpacing);
                var scale = controller.transform.lossyScale;
                var clearance = (controller.radius + controller.skinWidth) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                lineup[i] = arena.ConstrainToWallRing(target, clearance + 0.1f);
                var spawn = threshold - inward * (0.65f + i * tuning.introPlayerSpacing);
                Place(controller, spawn);
                player.FaceForScriptedMove(inward);
                var distance = Vector3.Distance(spawn, waypoints[0]) + Vector3.Distance(waypoints[^1], lineup[i]);
                for (var j = 1; j < waypoints.Length; j++)
                    distance += Vector3.Distance(waypoints[j - 1], waypoints[j]);
                walkDistance = Mathf.Max(walkDistance, distance);
            }
            arena.SetEntrancePassable(true);
            Physics.SyncTransforms();
            FrameParty();

            var encounter = GetComponent<EncounterManager>();
            var boss = encounter.PrimaryBoss;
            var reveal = tuning.introRevealDuration > 0f && gameplayCamera.orthographic ? encounter.CreateBossReveal(boss) : null;
            var revealStarted = false;
            void BeginReveal()
            {
                if (reveal == null || revealStarted || SoundCue.IsChangingScene) return;
                revealStarted = true;
                _reveal = reveal;
                boss.PlayIntro();
                StartCoroutine(ShowBoss(reveal));
            }

            var walkLimit = walkDistance / tuning.introWalkSpeed + 2f;
            var elapsed = 0f;
            while (_running && !SoundCue.IsChangingScene && elapsed < walkLimit)
            {
                var done = true;
                var clearedDoorway = true;
                for (var i = 0; i < party.Length; i++)
                {
                    var controller = controllers[i];
                    if (!controller || !controller.enabled) continue;
                    var position = controller.transform.position;
                    var waypoint = nextWaypoint[i];
                    clearedDoorway &= waypoint >= waypoints.Length;
                    var offset = (waypoint < waypoints.Length ? waypoints[waypoint] : lineup[i]) - position;
                    offset.y = 0f;
                    if (offset.sqrMagnitude <= 0.0004f && waypoint < waypoints.Length)
                    {
                        nextWaypoint[i]++;
                        done = false;
                        continue;
                    }
                    if (offset.sqrMagnitude <= 0.0001f)
                    {
                        controller.Move(Vector3.zero);
                        party[i].FaceForScriptedMove(inward);
                        continue;
                    }
                    party[i].FaceForScriptedMove(offset);
                    controller.Move(Vector3.ClampMagnitude(offset, tuning.introWalkSpeed * Time.deltaTime));
                    done = false;
                }
                if (!revealStarted)
                {
                    FrameParty();
                    if (clearedDoorway) BeginReveal();
                }
                if (done) break;
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (!_running || SoundCue.IsChangingScene) yield break;

            // keep a blocked controller from trapping the encounter in its intro.
            for (var i = 0; i < party.Length; i++)
            {
                var controller = controllers[i];
                if (!controller || !controller.enabled) continue;
                if ((controller.transform.position - lineup[i]).sqrMagnitude > 0.0004f)
                    Place(controller, lineup[i]);
                controller.Move(Vector3.zero);
                party[i].FaceForScriptedMove(gameplayInward);
            }
            if (!revealStarted)
            {
                FrameParty();
                BeginReveal();
            }
            arena.SetEntrancePassable(false);
            door.Close();
            while (_running && !SoundCue.IsChangingScene && ((door && door.IsMoving) || _reveal != null)) yield return null;
            if (!_running || SoundCue.IsChangingScene) yield break;
            if (revealStarted)
            {
                RestoreCamera();
                yield break;
            }

            var closePosition = gameplayCamera.transform.position;
            var closeSize = gameplayCamera.orthographicSize;
            if (revealMusic) revealMusic.Apply();
            elapsed = 0f;
            while (_running && elapsed < tuning.introRevealDuration)
            {
                var blend = Mathf.SmoothStep(0f, 1f, elapsed / tuning.introRevealDuration);
                gameplayCamera.transform.position = Vector3.Lerp(closePosition, _gameplayPosition, blend);
                gameplayCamera.orthographicSize = Mathf.Lerp(closeSize, _gameplaySize, blend);
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (_running) RestoreCamera();
        }

        private IEnumerator ShowBoss(BossEncounterReveal reveal)
        {
            yield return reveal.Play(gameplayCamera, _gameplayPosition, _gameplaySize, tuning.introRevealDuration,
                reachedBoss: () =>
                {
                    if (revealMusic) revealMusic.ApplyWithFade(reveal.SoundtrackFadeSeconds);
                });
            _reveal = null;
        }

        private static void Place(CharacterController controller, Vector3 position)
        {
            controller.enabled = false;
            controller.transform.position = position;
            controller.enabled = true;
        }

        private void RestoreCamera()
        {
            _running = false;
            if (!gameplayCamera) return;
            gameplayCamera.transform.position = _gameplayPosition;
            gameplayCamera.orthographicSize = _gameplaySize;
        }

        private void OnDisable()
        {
            _reveal?.Stop();
            _reveal = null;
            if (!_running) return;
            RestoreCamera();
            if (arena) arena.SetEntrancePassable(false);
        }
    }
}
