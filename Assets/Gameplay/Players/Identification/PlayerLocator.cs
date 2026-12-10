namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>Cosmetic, per-device identification shared by all player variants.</summary>
    [DefaultExecutionOrder(550), DisallowMultipleComponent, RequireComponent(typeof(Player))]
    public sealed class PlayerLocator : MonoBehaviour
    {
        private const float FadeInSeconds = 0.12f;
        private const float FadeOutSeconds = 0.28f;
        private const float BeamWhiteMix = 0.65f;
        private const float BeamSoftness = 0.8f;
        private const float BeamNoise = 0.1f;
        private const int NumberPixels = 14;
        private const float NumberWhiteMix = 0.25f;

        [SerializeField] private PlayerLocateTuning tuning;
        [SerializeField] private GameObject visuals;
        [SerializeField] private MeshRenderer beam;
        [SerializeField] private Canvas numberCanvas;
        [SerializeField] private Text number;

        private Player _player;
        private PlayerInput _input;
        private PlayerCharacterSelect _selector;
        private GameManager _manager;
        private InputActionAsset _actions;
        private InputAction _locate;
        private MaterialPropertyBlock _properties;
        private bool _requireRelease = true;
        private float _startedAt, _endsAt, _readyAt, _fadeIn, _fadeOut;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _player = GetComponent<Player>();
            _input = GetComponent<PlayerInput>();
            _selector = GetComponent<PlayerCharacterSelect>();
        }

        private void OnEnable()
        {
            _actions = null;
            _locate = null;
            _manager = FindFirstObjectByType<GameManager>();
            _requireRelease = true;
            SceneManager.activeSceneChanged += SceneChanged;
        }

        private bool CanDisplay => tuning && visuals && !GameManager.IsSceneLoading;

        private bool Allowed => CanDisplay && _player.isActiveAndEnabled
            && _player.HasActiveInput
            && Time.timeScale > 0f
            && (_selector == null || _selector.State != PlayerCharacterSelect.SelectState.Selecting)
            && (_manager == null || (!_manager.IsGamePaused && _manager.State is GameState.Lobby or GameState.Encounter));

        private void Update()
        {
            if (_actions != _input.actions)
            {
                _actions = _input.actions;
                _locate = _actions != null ? _actions.FindAction("Player/LocatePlayer", false) : null;
                _requireRelease = true;
            }
            if (!Allowed || _locate == null || !_locate.enabled)
            {
                Cancel();
                _requireRelease = true;
                return;
            }
            if (!_locate.IsPressed()) _requireRelease = false;
            if (!_requireRelease && _locate.WasPressedThisFrame()) TryLocate();
        }

        internal void LocateForSelection() => TryLocate();

        private bool TryLocate()
        {
            if (!Allowed || Time.time < _readyAt || visuals.activeSelf) return false;

            _startedAt = Time.time;
            _endsAt = _startedAt + Mathf.Max(0.01f, tuning.duration);
            _readyAt = _startedAt + Mathf.Max(0f, tuning.cooldown);
            _fadeIn = Mathf.Min(FadeInSeconds, (_endsAt - _startedAt) * 0.5f);
            _fadeOut = Mathf.Min(FadeOutSeconds, (_endsAt - _startedAt) * 0.5f);
            visuals.SetActive(true);
            return true;
        }

        private void LateUpdate()
        {
            if (!visuals || !visuals.activeSelf) return;
            if (!Allowed || Time.time >= _endsAt) { Cancel(); return; }

            var camera = Camera.main;
            if (camera == null) return;

            var age = Time.time - _startedAt;
            var fade = Mathf.Min(Mathf.SmoothStep(0f, 1f, age / _fadeIn),
                Mathf.SmoothStep(0f, 1f, (_endsAt - Time.time) / _fadeOut));
            var accent = _player.CharacterTint;
            var beamColor = Color.Lerp(accent, Color.white, BeamWhiteMix);
            beamColor.a = tuning.opacity * fade;

            _properties.SetColor("_BeamColour", beamColor);
            _properties.SetFloat("_BeamSoftness", BeamSoftness);
            _properties.SetFloat("_BeamNoise", BeamNoise);
            _properties.SetFloat("_BeamTime", Time.time);
            _properties.SetFloat("_BeamFloor", transform.position.y);

            beam.SetPropertyBlock(_properties);

            numberCanvas.worldCamera = camera;
            numberCanvas.transform.rotation = camera.transform.rotation;

            var pixels = tuning.pixelRenderer != null ? tuning.pixelRenderer.Resolution.y : 360;
            var viewHeight = camera.orthographic ? 2f * camera.orthographicSize
                : Vector3.Distance(camera.transform.position, numberCanvas.transform.position) * 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            numberCanvas.transform.localScale = Vector3.one * (viewHeight / Mathf.Max(1, pixels) * NumberPixels / number.fontSize);
            number.text = "P" + (_player.PlayerIndex + 1);

            var numberColor = Color.Lerp(accent, Color.white, NumberWhiteMix);
            numberColor.a = fade;

            number.color = numberColor;
        }

        private void Cancel()
        {
            if (visuals) visuals.SetActive(false);
        }

        private void SceneChanged(Scene oldScene, Scene newScene)
        {
            Cancel();
            _readyAt = Time.time;
            _requireRelease = true;
            _manager = FindFirstObjectByType<GameManager>();
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            Cancel();
            _requireRelease = true;
        }
    }
}
