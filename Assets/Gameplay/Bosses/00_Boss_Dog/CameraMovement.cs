using UnityEngine;
using System;
using System.Collections;

namespace Game50033
{
    public class CameraMovement : MonoBehaviour
    {
        [SerializeField] private PlayerCameraFollowTuning tuning;
        private Vector3 Offset => tuning != null ? tuning.cameraOffset : offset;
        private bool FollowBeforeIntro => tuning != null && tuning.followPlayersBeforeIntro;
        private float FollowSmoothing => tuning != null ? tuning.followSmoothing : smoothing;
        private float PanSmoothing => tuning != null ? tuning.panSmoothing : panSmoothing;

        [Tooltip("Camera position relative to what it's looking at. Matches a camera at (0, 10, -10) looking at (0, 0, 0).")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 10f, -10f);

        [Tooltip("How tightly it follows the player. Higher = tighter, 0 = snaps.")]
        [SerializeField, Min(0f)] private float smoothing = 8f;

        [Header("Focus (e.g. boss intro)")]
        [Tooltip("How fast it pans to and from a focus target. Lower = slower, more cinematic pan.")]
        [SerializeField, Min(0.1f)] private float panSmoothing = 2.5f;
        public event Action FocusReached;
        public event Action FocusHoldEnded;
        public event Action FocusFinished;
        public bool IsFocusing => _focusTarget != null;

        private float _revealAt = float.PositiveInfinity;
        private Transform _target;
        private Transform _focusTarget;
        private Vector3 _holdPoint;
        private Vector3 _restLookAt;
        private bool _holding;
        private bool _introDone;
        private Coroutine _focusRoutine;
        private BossEncounterReveal _bossReveal;
        private GameSession _session;

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            // the viewpoint authored in the scene is the encounter's fixed camera unless something holds elsewhere.  
            _restLookAt = transform.position - Offset;
        }

        private Vector3 GetPlayerLookAt()
        {
            // Frame everyone in the current roster including downed players
            Vector3 totalPosition = Vector3.zero;
            int playerCount = 0;
            if (_session != null)
            {
                foreach (var player in _session.Players)
                {
                    if (player == null || !player.gameObject.activeInHierarchy) continue;
                    totalPosition += player.transform.position;
                    playerCount++;
                }
            }

            return playerCount > 0 ? totalPosition / playerCount : _target != null ? _target.position : _restLookAt;
        }

        public void SetTarget(Transform newTarget, bool snap = false)
        {
            _target = newTarget;
            if (snap && _target != null && !IsFocusing && !_holding) transform.position = _target.position + Offset;
        }

        // Set the fixed view for after the reveal
        public void HoldAt(Vector3 point)
        {
            _holdPoint = point;
            _holding = true;
        }

        // Pans to 'focus', stays on it for 'holdTime' seconds, then pans back to the fixed viewpoint.
        public void FocusOn(Transform focus, float panTime, float holdTime)
        {
            if (focus == null) return;
            // an approach that was following a player ends here, so the pan returns to where it left off.
            if (!_holding && !_introDone) _restLookAt = transform.position - Offset;
            CancelBossReveal();
            if (_focusRoutine != null) StopCoroutine(_focusRoutine);
            _focusRoutine = StartCoroutine(FocusRoutine(focus, panTime, holdTime));
        }

        internal void FocusOnBoss(Transform focus, float panTime, float holdTime, BossEncounterReveal reveal)
        {
            if (reveal == null || !TryGetComponent(out Camera camera) || !camera.orthographic)
            {
                FocusOn(focus, panTime, holdTime);
                return;
            }

            CancelBossReveal();
            if (_focusRoutine != null) StopCoroutine(_focusRoutine);
            if (!_holding && !_introDone) _restLookAt = transform.position - Offset;
            _focusTarget = focus;
            _bossReveal = reveal;
            var end = (_holding ? _holdPoint : _restLookAt) + Offset;
            _focusRoutine = StartCoroutine(BossFocusRoutine(camera, end, panTime, holdTime));
        }

        private IEnumerator BossFocusRoutine(Camera camera, Vector3 end, float panTime, float holdTime)
        {
            yield return _bossReveal.Play(camera, end, camera.orthographicSize, 2f * panTime + holdTime,
                () => FocusReached?.Invoke(), () => FocusHoldEnded?.Invoke());
            _bossReveal = null;
            _focusTarget = null;
            _focusRoutine = null;
            if (SoundCue.IsChangingScene) yield break;
            _introDone = true;
            FocusFinished?.Invoke();
        }

        internal void CancelBossReveal()
        {
            if (_bossReveal == null) return;
            if (_focusRoutine != null) StopCoroutine(_focusRoutine);
            _bossReveal.Stop();
            _bossReveal = null;
            _focusTarget = null;
            _focusRoutine = null;
        }

        private void OnDisable() => CancelBossReveal();

        private IEnumerator FocusRoutine(Transform focus, float panTime, float holdTime)
        {
            _focusTarget = focus;
            _revealAt = Time.time + panTime;
            yield return new WaitForSeconds(panTime + holdTime);

            FocusHoldEnded?.Invoke();
            _focusTarget = null;
            yield return new WaitForSeconds(panTime);

            _focusRoutine = null;
            _introDone = true;
            FocusFinished?.Invoke();
        }

        private void LateUpdate()
        {
            if (_bossReveal != null) return;
            if (_focusRoutine != null && Time.time >= _revealAt)
            {
                _revealAt = float.PositiveInfinity;
                FocusReached?.Invoke();
            }
            Vector3 lookAt;
            if (_focusTarget != null) lookAt = _focusTarget.position;
            else if (_holding) lookAt = _holdPoint;
            else if (FollowBeforeIntro && !_introDone && _focusRoutine == null) lookAt = GetPlayerLookAt();
            else lookAt = _restLookAt;

            // pan slowly while focusing or returning from a focus, settle quickly otherwise
            float speed = (_focusTarget != null || _focusRoutine != null) ? PanSmoothing : FollowSmoothing;

            Vector3 desired = lookAt + Offset;
            if (speed <= 0f)
                transform.position = desired;
            else
                transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }

    }
}
