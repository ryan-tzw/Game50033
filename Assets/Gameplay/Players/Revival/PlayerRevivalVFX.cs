namespace Game50033
{
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [DisallowMultipleComponent, RequireComponent(typeof(PlayerHealth), typeof(Player))]
    [DefaultExecutionOrder(400)]
    public sealed class PlayerRevivalVFX : MonoBehaviour
    {
        [SerializeField] private DownedIndicator downedPrefab;
        [SerializeField] private RevivalEffect revivalPrefab;
        [SerializeField, Min(0.01f)] private float beamLeadSeconds = 2f;
        [SerializeField, Min(0.01f)] private float pillarWidth = 1.63125f;
        [SerializeField, Min(0.01f)] private float pillarHeight = 1.8f;
        private Player _player;
        private PlayerHealth _health;
        private DownedIndicator _downed;
        private RevivalEffect _revival;
        private bool _awaitingRevival, _finishing;
        private float _downedDuration;

        private void Awake()
        {
            _player = GetComponent<Player>();
            _health = GetComponent<PlayerHealth>();
        }

        private void OnEnable()
        {
            if (downedPrefab == null || revivalPrefab == null || !revivalPrefab.IsConfigured)
            {
                Debug.LogError("Assign the downed and revival prefabs", this);
                enabled = false;
                return;
            }
            if (_downed == null) _downed = Instantiate(downedPrefab, transform);
            if (_revival == null) _revival = Instantiate(revivalPrefab, transform);
            Clear();
            _health.Downed += HandleDowned;
            _health.Revived += HandleRevived;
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
            var successfulRevival = _awaitingRevival && _player.isActiveAndEnabled && !_health.RevivalPrevented;
            // HealthReset clears the pending revival before Revived fires
            Clear();
            if (!successfulRevival) return;
            _finishing = true;
            _revival.gameObject.SetActive(true);
            _revival.PlayFinish();
        }

        private void LateUpdate()
        {
            if (!_player.isActiveAndEnabled || !_health.isActiveAndEnabled) { Clear(); return; }
            _downed.transform.rotation = Quaternion.identity;
            _revival.SetBillboard(Camera.main, pillarWidth, pillarHeight);
            if (_health.IsDowned)
            {
                if (!_awaitingRevival) HandleDowned();
                _downed.gameObject.SetActive(true);
                var remaining = _health.RevivalRemaining;
                _downed.Refresh(_player.CharacterTint, 1 - remaining / _downedDuration, _health.RevivalPrevented, remaining, remaining <= beamLeadSeconds, Camera.main);
                var showBeam = !_health.RevivalPrevented && remaining <= beamLeadSeconds;
                if (showBeam)
                {
                    _revival.gameObject.SetActive(true);
                    _revival.SetApproach(1 - Mathf.Clamp01(remaining / Mathf.Max(0.01f, beamLeadSeconds)));
                }
                else HideRevival();
            }
            else if (_finishing)
            {
                if (_revival.FinishComplete) Clear();
            }
            else Clear();
        }

        private void HideRevival()
        {
            _revival.Clear();
            _revival.gameObject.SetActive(false);
        }

        private void Clear()
        {
            _awaitingRevival = _finishing = false;
            if (_downed != null) _downed.gameObject.SetActive(false);
            if (_revival != null) HideRevival();
        }

        private void SceneChanged(Scene oldScene, Scene newScene) => Clear();

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Downed -= HandleDowned;
                _health.Revived -= HandleRevived;
                _health.HealthReset -= Clear;
            }
            SceneManager.activeSceneChanged -= SceneChanged;
            Clear();
        }
    }
}
