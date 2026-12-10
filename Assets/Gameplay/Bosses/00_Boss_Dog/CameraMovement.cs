using UnityEngine;
using System;
using System.Collections;

namespace Game50033
{
    public class CameraMovement : MonoBehaviour
    {
        [SerializeField] private PlayerCameraFollowTuning tuning;
        [Tooltip("Only apply the combat bias. Use the scene's camera framing and let its other presentations control the camera.")]
        [SerializeField] private bool bossBiasOnly;
        private Vector3 Offset => tuning != null && !bossBiasOnly ? tuning.cameraOffset : offset;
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
        private EncounterManager _encounter;
        private BaseBoss _encounterBoss;
        private Vector3 _bossBias;

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            // the viewpoint authored in the scene is the encounter's fixed camera unless something holds elsewhere.  
            _restLookAt = transform.position - Offset;
        }

        private void Start()
        {
            _encounter = FindFirstObjectByType<EncounterManager>();
            if (_encounter) _encounterBoss = _encounter.PrimaryBoss;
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
            // Death cinematics restore the biased framing before handing the camera back.
            if (_bossReveal != null || (_encounterBoss && _encounterBoss.State == BossState.Dying)) return;

            var nextBias = UpdateBossBias();
            if (bossBiasOnly)
            {
                // Apply only the change in bias so authored framing and additive camera shake are preserved.
                if (!nextBias.Equals(_bossBias)) transform.position += nextBias - _bossBias;
                _bossBias = nextBias;
                return;
            }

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
            var basePosition = speed <= 0f ? desired : Vector3.Lerp(transform.position - _bossBias,
                desired, 1f - Mathf.Exp(-speed * Time.deltaTime));
            transform.position = basePosition + nextBias;
            _bossBias = nextBias;
        }

        private Vector3 UpdateBossBias()
        {
            if (!tuning) return Vector3.zero;

            var target = Vector3.zero;
            if (tuning.enableBossBias && _focusRoutine == null && _encounter && _encounter.IsFightStarted
                && _encounter.FlowManager && _encounter.FlowManager.State == GameState.Encounter
                && _encounterBoss && _encounterBoss.isActiveAndEnabled && !_encounterBoss.IsDefeated)
            {
                var anchor = _holding ? _holdPoint : _restLookAt;
                target = _encounterBoss.transform.position - anchor;
                target.y = 0f;
                target = Vector3.ClampMagnitude(target * tuning.bossInfluence, tuning.bossMaxOffset);
            }

            return Vector3.Lerp(_bossBias, target, 1f - Mathf.Exp(-tuning.bossBiasSmoothing * Time.deltaTime));
        }

    }
}
