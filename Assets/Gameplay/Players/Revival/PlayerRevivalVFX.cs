namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.Utilities;
    using UnityEngine.SceneManagement;

    [DisallowMultipleComponent, RequireComponent(typeof(PlayerHealth), typeof(Player))]
    [DefaultExecutionOrder(400)]
    public sealed class PlayerRevivalVFX : MonoBehaviour
    {
        [SerializeField] private DownedIndicator downedPrefab;
        [SerializeField] private RevivalEffect revivalPrefab;
        [SerializeField] private PlayerRevivalTuning tuning;
        private Player _player;
        private PlayerInput _input;
        private Gamepad _rumbling;
        private float _rumbleEnds;
        private PlayerHealth _health;
        private DownedIndicator _downed;
        private RevivalEffect _revival;
        private bool _awaitingRevival, _finishing;
        private float _downedDuration;

        private void Awake()
        {
            _player = GetComponent<Player>();
            _health = GetComponent<PlayerHealth>();
            _input = GetComponent<PlayerInput>();
        }

        private void OnEnable()
        {
            if (tuning == null || downedPrefab == null || revivalPrefab == null || !revivalPrefab.IsConfigured)
            {
                Debug.LogError("Assign the revival tuning and both prefabs.", this);
                enabled = false;
                return;
            }
            if (_downed == null) _downed = Instantiate(downedPrefab, transform);
            if (_revival == null) _revival = Instantiate(revivalPrefab, transform);
            Clear();
            _health.Downed += HandleDowned;
            _health.RevivalCompleted += HandleRevived;
            _health.HealthReset += Clear;
            SceneManager.activeSceneChanged += SceneChanged;
            if (_health.IsDowned) HandleDowned();
        }

        private void HandleDowned()
        {
            Clear();
            _awaitingRevival = true;
            // Use the initial duration to fill the ring while PlayerHealth handles the countdown
            _downedDuration = Mathf.Max(0.01f, _health.RevivalRemaining);
        }

        private void HandleRevived()
        {
            Clear();
            if (!_player.isActiveAndEnabled || GameManager.IsSceneLoading) return;
            _finishing = true;
            _revival.gameObject.SetActive(true);
            _revival.PlayFinish(tuning.finishIntensity);
            if (Application.isFocused) PlayPairedRumble();
        }

        private void PlayPairedRumble()
        {
            if (!_player.HasActiveInput || tuning.rumbleSeconds <= 0f) return;
            foreach (var device in _input.devices)
            {
                if (device is not Gamepad pad || !pad.native || !pad.added) continue;
                _rumbling = pad;
                _rumbleEnds = Time.unscaledTime + tuning.rumbleSeconds;
                pad.SetMotorSpeeds(tuning.rumbleLow, tuning.rumbleHigh);
                break;
            }
        }

        private void LateUpdate()
        {
            if (!_player.isActiveAndEnabled || !_health.isActiveAndEnabled || GameManager.IsSceneLoading) { Clear(); return; }
            if (_rumbling != null && (Time.unscaledTime >= _rumbleEnds || !_rumbling.added
                || !_player.HasActiveInput || !_input.devices.ContainsReference(_rumbling))) StopRumble();
            var camera = Camera.main;
            _downed.transform.rotation = Quaternion.identity;
            _revival.SetBillboard(camera, tuning.pillarWidth, tuning.pillarHeight);
            if (_health.IsDowned)
            {
                if (!_awaitingRevival) HandleDowned();
                _downed.gameObject.SetActive(true);
                var remaining = _health.RevivalRemaining;
                var showBeam = !_health.RevivalPrevented && remaining <= tuning.beamLeadSeconds;
                _downed.Refresh(_player.CharacterTint, 1 - remaining / _downedDuration, _health.RevivalPrevented,
                    remaining, showBeam, camera, tuning);
                if (showBeam)
                {
                    _revival.gameObject.SetActive(true);
                    _revival.SetApproach(1 - Mathf.Clamp01(remaining / Mathf.Max(0.01f, tuning.beamLeadSeconds)),
                        tuning.initialIntensity, tuning.peakIntensity);
                }
                else HideRevival();
            }
            else if (_finishing)
            {
                if (_revival.FinishComplete)
                {
                    _finishing = false;
                    HideRevival();
                }
            }
        }

        private void HideRevival()
        {
            _revival.Clear();
            _revival.gameObject.SetActive(false);
        }

        private void Clear()
        {
            StopRumble();
            _awaitingRevival = _finishing = false;
            if (_downed != null) _downed.gameObject.SetActive(false);
            if (_revival != null) HideRevival();
        }

        private void SceneChanged(Scene oldScene, Scene newScene) => Clear();

        private void StopRumble()
        {
            if (_rumbling != null && _rumbling.added) _rumbling.SetMotorSpeeds(0f, 0f);
            _rumbling = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopRumble();
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Downed -= HandleDowned;
                _health.RevivalCompleted -= HandleRevived;
                _health.HealthReset -= Clear;
            }
            SceneManager.activeSceneChanged -= SceneChanged;
            Clear();
        }
    }
}
