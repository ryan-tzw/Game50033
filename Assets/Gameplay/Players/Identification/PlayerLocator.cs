namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>Cosmetic, per-device identification shared by all player variants.</summary>
    [DefaultExecutionOrder(550), DisallowMultipleComponent, RequireComponent(typeof(Player))]
    public sealed class PlayerLocator : MonoBehaviour
    {
        private const float FadeInSeconds = 0.12f;
        private const float FadeOutSeconds = 0.28f;
        private const float BeamHeight = 2f;
        private const float BeamRadius = 0.48f;
        private const float BeamWhiteMix = 0.65f;
        private const float BeamSoftness = 0.8f;
        private const float BeamNoise = 0.1f;
        private const float NumberHeight = 0.75f;
        private const int NumberPixels = 14;
        private const float NumberWhiteMix = 0.25f;
        private const float NumberBorderPixels = 1f;
        private static readonly Color NumberBorder = new(0.025f, 0.015f, 0.04f, 0.9f);

        [SerializeField] private PlayerLocateTuning tuning;
        private Player _player;
        private PlayerInput _input;
        private PlayerCharacterSelect _selector;
        private GameManager _manager;
        private InputActionAsset _actions;
        private InputAction _locate;
        private GameObject _root;
        private MeshRenderer _beam;
        private Text _number;
        private Outline _numberBorder;
        private Canvas _canvas;
        private MaterialPropertyBlock _properties;
        private bool _active, _requireRelease = true;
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
            _properties ??= new MaterialPropertyBlock();
            _player = GetComponent<Player>();
            _input = GetComponent<PlayerInput>();
            _selector = GetComponent<PlayerCharacterSelect>();

            _actions = null;
            _locate = null;
            _manager = FindFirstObjectByType<GameManager>();
            _requireRelease = true;
            SceneManager.activeSceneChanged += SceneChanged;
        }

        private bool Allowed => tuning != null && _player.isActiveAndEnabled
            && _player.HasActiveInput && !_player.Health.IsDowned && !GameManager.IsSceneLoading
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
            if (!Allowed || Time.time < _readyAt || _active || tuning.beamMaterial == null || tuning.coneMesh == null) return false;
            BuildVisuals();
            _startedAt = Time.time;
            _endsAt = _startedAt + Mathf.Max(0.01f, tuning.duration);
            _readyAt = _startedAt + Mathf.Max(0f, tuning.cooldown);

            _fadeIn = Mathf.Min(Mathf.Max(0f, FadeInSeconds), (_endsAt - _startedAt) * 0.5f);
            _fadeOut = Mathf.Min(Mathf.Max(0f, FadeOutSeconds), (_endsAt - _startedAt) * 0.5f);
            _active = true;
            _root.SetActive(true);
            return true;
        }

        private void BuildVisuals()
        {
            if (_root != null) return;

            _root = new GameObject("Locate Player " + (_player.PlayerIndex + 1));

            var beam = new GameObject("Visual beam") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            beam.transform.SetParent(_root.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = tuning.coneMesh;

            _beam = beam.AddComponent<MeshRenderer>();
            _beam.sharedMaterial = tuning.beamMaterial;
            _beam.shadowCastingMode = ShadowCastingMode.Off;
            _beam.receiveShadows = false;

            var label = new GameObject("Temporary player number", typeof(RectTransform));
            label.transform.SetParent(_root.transform, false);

            _canvas = label.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;

            var rect = (RectTransform)label.transform;
            rect.sizeDelta = new Vector2(64, 32);

            var textObject = new GameObject("Number", typeof(RectTransform));
            textObject.transform.SetParent(label.transform, false);

            var textRect = (RectTransform)textObject.transform;

            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;

            _number = textObject.AddComponent<Text>();
            _number.fontSize = 24;
            _number.alignment = TextAnchor.MiddleCenter;
            _number.raycastTarget = false;
            _numberBorder = textObject.AddComponent<Outline>();
        }

        private void LateUpdate()
        {
            if (!_active) return;
            if (!Allowed || _root == null || Time.time >= _endsAt) { Cancel(); return; }

            var camera = Camera.main;
            if (camera == null) { Cancel(); return; }

            var age = Time.time - _startedAt;
            var remaining = _endsAt - Time.time;
            var fade = Mathf.Min(_fadeIn > 0f ? Mathf.SmoothStep(0, 1, age / _fadeIn) : 1f,
                _fadeOut > 0f ? Mathf.SmoothStep(0, 1, remaining / _fadeOut) : 1f);
            var accent = _player.Character != null ? _player.Character.Tint : _player.PlayerColor;
            _root.transform.position = transform.position;

            _beam.transform.SetLocalPositionAndRotation(Vector3.up * BeamHeight, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            _beam.transform.localScale = new Vector3(BeamRadius, BeamRadius, BeamHeight);
            var beamColor = Color.Lerp(accent, Color.white, BeamWhiteMix);
            beamColor.a = tuning.opacity * fade;

            _properties.SetColor("_BeamColour", beamColor);
            _properties.SetFloat("_BeamSoftness", BeamSoftness);
            _properties.SetFloat("_BeamNoise", BeamNoise);
            _properties.SetFloat("_BeamTime", Time.time);
            _properties.SetFloat("_BeamFloor", transform.position.y);

            _beam.SetPropertyBlock(_properties);

            _canvas.gameObject.SetActive(tuning.numberFont != null);
            _canvas.worldCamera = camera;
            _canvas.transform.SetPositionAndRotation(transform.position + Vector3.up * NumberHeight, camera.transform.rotation);

            var pixels = tuning.pixelRenderer != null ? tuning.pixelRenderer.Resolution.y : 360;
            var viewHeight = camera.orthographic ? 2f * camera.orthographicSize
                : Vector3.Distance(camera.transform.position, _canvas.transform.position) * 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            _canvas.transform.localScale = Vector3.one * (viewHeight / Mathf.Max(1, pixels) * NumberPixels / _number.fontSize);
            _number.font = tuning.numberFont;
            _number.text = "P" + (_player.PlayerIndex + 1);

            var numberColor = Color.Lerp(accent, Color.white, NumberWhiteMix);
            numberColor.a = fade;

            _number.color = numberColor;
            _numberBorder.effectColor = NumberBorder;
            _numberBorder.effectDistance = new Vector2(NumberBorderPixels, -NumberBorderPixels)
                * (_number.fontSize / (float)Mathf.Max(1, NumberPixels));
        }

        private void Cancel()
        {
            _active = false;
            if (_root != null) _root.SetActive(false);
        }

        private void SceneChanged(Scene oldScene, Scene newScene)
        {
            Cancel();
            if (_root != null) Destroy(_root);
            _root = null;
            _readyAt = Time.time;
            _requireRelease = true;
            _manager = FindFirstObjectByType<GameManager>();
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            Cancel();
            if (_root != null) Destroy(_root);
            _root = null;
            _requireRelease = true;
        }
    }
}
