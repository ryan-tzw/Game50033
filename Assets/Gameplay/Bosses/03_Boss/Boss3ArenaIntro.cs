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

        private Vector3 _gameplayPosition;
        private float _gameplaySize;
        private bool _running;

        private void Awake() => GetComponent<EncounterManager>().SetIntro(CreateSequence);

        private IEnumerator CreateSequence(IReadOnlyList<Player> players)
        {
            if (!isActiveAndEnabled || !arena || !arena.EntranceDoor || !gameplayCamera || !tuning) return null;

            var party = players.Where(player => player && player.gameObject.activeInHierarchy)
                .OrderBy(player => player.PlayerIndex).ToArray();
            return party.Length == 0 ? null : WalkIn(party);
        }

        private IEnumerator WalkIn(Player[] party)
        {
            var door = arena.EntranceDoor;
            var threshold = door.transform.position;
            var inward = door.transform.forward;
            var alongWall = door.transform.right;
            var controllers = new CharacterController[party.Length];
            var lineup = new Vector3[party.Length];
            var throughDoor = new bool[party.Length];

            _running = true;
            _gameplayPosition = gameplayCamera.transform.position;
            _gameplaySize = gameplayCamera.orthographicSize;
            var focus = threshold + Vector3.up * 0.55f + inward * 0.35f;
            var depth = Vector3.Dot(_gameplayPosition - focus, gameplayCamera.transform.forward);
            gameplayCamera.transform.position = focus + gameplayCamera.transform.forward * depth;
            gameplayCamera.orthographicSize = tuning.introCameraSize;
            door.Open();
            arena.SetEntrancePassable(true);

            for (var i = 0; i < party.Length; i++)
            {
                var player = party[i];
                player.GetComponent<PlayerInput>().DeactivateInput();
                player.enabled = false;
                var controller = controllers[i] = player.GetComponent<CharacterController>();
                lineup[i] = threshold + inward * 1.45f
                    + alongWall * ((i - (party.Length - 1) * 0.5f) * tuning.introPlayerSpacing);
                Place(controller, threshold - inward * (0.65f + i * tuning.introPlayerSpacing));
                player.FaceForScriptedMove(inward);
            }
            Physics.SyncTransforms();

            var crossing = threshold + inward * 0.45f;
            var walkLimit = (3f + party.Length * tuning.introPlayerSpacing) / tuning.introWalkSpeed + 1f;
            var elapsed = 0f;
            while (_running && elapsed < walkLimit)
            {
                var done = true;
                for (var i = 0; i < party.Length; i++)
                {
                    var controller = controllers[i];
                    if (!controller || !controller.enabled) continue;
                    var position = controller.transform.position;
                    throughDoor[i] |= Vector3.Dot(position - crossing, inward) >= -0.02f;
                    var offset = (throughDoor[i] ? lineup[i] : crossing) - position;
                    offset.y = 0f;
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
                if (done) break;
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (!_running) yield break;

            // keep a blocked controller from trapping the encounter in its intro.
            for (var i = 0; i < party.Length; i++)
            {
                var controller = controllers[i];
                if (!controller || !controller.enabled) continue;
                if ((controller.transform.position - lineup[i]).sqrMagnitude > 0.0004f)
                    Place(controller, lineup[i]);
                controller.Move(Vector3.zero);
                party[i].FaceForScriptedMove(inward);
            }
            arena.SetEntrancePassable(false);
            door.Close();
            while (_running && door && door.IsMoving) yield return null;
            if (!_running) yield break;

            var closePosition = gameplayCamera.transform.position;
            elapsed = 0f;
            while (_running && elapsed < tuning.introRevealDuration)
            {
                var blend = Mathf.SmoothStep(0f, 1f, elapsed / tuning.introRevealDuration);
                gameplayCamera.transform.position = Vector3.Lerp(closePosition, _gameplayPosition, blend);
                gameplayCamera.orthographicSize = Mathf.Lerp(tuning.introCameraSize, _gameplaySize, blend);
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (_running) RestoreCamera();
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
            if (!_running) return;
            RestoreCamera();
            if (arena) arena.SetEntrancePassable(false);
        }
    }
}
