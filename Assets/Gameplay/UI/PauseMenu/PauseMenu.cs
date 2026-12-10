namespace Game50033
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.UI;
    using UnityEngine.InputSystem.Users;
    using UnityEngine.UIElements;

    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private MainMenuTuning tuning;

        private VisualElement _overlay;
        private Image _backdrop;
        private Button _resume;
        private CrescendoMenuControls.FloatingNote _focusNote;
        private Coroutine _capture;
        private RenderTexture _blurredFrame;
        private CrescendoPanelTransition _transition;
        private VisualElement _card;
        private SettingsPanel _settingsView;
        private int _settingsClosedFrame = -1;
        private InputAction _moveAction, _submitAction, _clickAction;
        private InputDevice _moveDevice, _submitDevice, _clickDevice, _pendingMove;
        private VisualElement _playerBadge;
        private Image _instrument;
        private Label _playerNumber;
        private Button _feedbackOption;
        private float _badgeShownAt;
        private const float BadgeSize = 34f;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _overlay = root.Q("pause-overlay");
            _backdrop = root.Q<Image>("pause-backdrop");
            _resume = root.Q<Button>("resume");
            var retry = root.Q<Button>("retry-encounter");
            var restart = root.Q<Button>("restart");
            var quit = root.Q<Button>("quit");

            _focusNote = StyleScreen(root, tuning, persistSettings: true, out _settingsView);
            _card = root.Q("pause-card");
            WireSettings(root, _settingsView, CloseSettings);
            BindSelectionFeedback();
            _transition = new CrescendoPanelTransition(_card, tuning.decorations.transitions, tuning.theme.Coral);
            _transition.Reset(false);
            _resume.clicked += gameManager.TogglePauseMenu;
            retry.style.display = gameManager.CanRetryEncounter ? DisplayStyle.Flex : DisplayStyle.None;
            retry.clicked += gameManager.RetryEncounter;
            restart.style.display = gameManager.State == GameState.Lobby ? DisplayStyle.None : DisplayStyle.Flex;
            restart.clicked += gameManager.ReturnToLobby;
            quit.clicked += gameManager.ReturnToMainMenu;

            if (tuning.pauseBlurShader != null && tuning.pauseBlurRadius > 0f && !Application.isBatchMode)
            {
                _overlay.style.visibility = Visibility.Hidden;
                _capture = StartCoroutine(CaptureBackdrop());
            }
            else
            {
                Open();
            }
        }

        internal void Open()
        {
            HideSelectionFeedback();
            _card.style.display = DisplayStyle.Flex;
            _card.SetEnabled(true);
            if (_capture != null) return;
            _transition.SetVisible(true);
            _resume.schedule.Execute(_resume.Focus);
        }

        internal void Close()
        {
            _pendingMove = null;
            if (_settingsView.IsVisible)
            {
                VolumeSettings.Save();
                gameObject.SetActive(false);
                return;
            }
            _card.SetEnabled(false);
            _transition.SetVisible(false, afterClose: () => gameObject.SetActive(false));
        }

        internal bool TryCloseSettings()
        {
            if (_settingsView?.IsOpen == true)
            {
                CloseSettings();
                return true;
            }

            // Escape can arrive both as a UI cancel and through GameManager in the same frame.
            return _settingsView?.IsVisible == true || _settingsClosedFrame == Time.frameCount;
        }

        private void CloseSettings()
        {
            VolumeSettings.Save();
            _settingsClosedFrame = Time.frameCount;
            ReturnToPause(_settingsView, _card, _card.Q<Button>("settings"));
        }

        internal static CrescendoMenuControls.FloatingNote StyleScreen(VisualElement root, MainMenuTuning tuning)
        {
            var note = StyleScreen(root, tuning, persistSettings: false, out var settings);
            WireSettings(root, settings);
            return note;
        }

        private static CrescendoMenuControls.FloatingNote StyleScreen(VisualElement root, MainMenuTuning tuning,
            bool persistSettings, out SettingsPanel settings)
        {
            var controls = new CrescendoMenuControls(tuning);
            var options = root.Q("pause-options");
            var card = root.Q("pause-card");
            controls.DecorateCard(card, options);
            controls.AddPauseMotif(card);
            controls.StyleHeading(root.Q<Label>("pause-title"));
            controls.StyleButton(root.Q<Button>("resume"), "play");
            controls.StyleButton(root.Q<Button>("retry-encounter"), "rotate-ccw");
            controls.StyleButton(root.Q<Button>("restart"), "arrow-left");
            controls.StyleButton(root.Q<Button>("settings"), "settings");
            controls.StyleButton(root.Q<Button>("quit"), "house");
            options.Add(InputPromptGlyphs.Navigation(tuning.theme, false, "Move"));
            var host = root.Q("settings-host");
            var adjust = InputPromptGlyphs.Navigation(tuning.theme, true, "Adjust");
            settings = new SettingsPanel(host, adjust, controls, tuning, persistSettings);
            var hints = new VisualElement();
            hints.AddToClassList("settings-hints");
            hints.Add(InputPromptGlyphs.Navigation(tuning.theme, false, "Move"));
            hints.Add(adjust);
            host.Q("settings-options").Add(hints);
            return controls.AddFloatingNote(root.Q("pause-overlay"));
        }

        private static void WireSettings(VisualElement root, SettingsPanel view, System.Action back = null)
        {
            var card = root.Q("pause-card");
            var button = card.Q<Button>("settings");
            button.clicked += () =>
            {
                card.style.display = DisplayStyle.None;
                view.Open();
            };
            back ??= () => ReturnToPause(view, card, button);
            view.Back.clicked += back;
            root.RegisterCallback<NavigationCancelEvent>(evt =>
            {
                if (!view.IsOpen) return;
                back();
                evt.StopPropagation();
            });
        }

        private static void ReturnToPause(SettingsPanel view, VisualElement card, Button button)
        {
            view.Close(() =>
            {
                card.style.display = DisplayStyle.Flex;
                button.schedule.Execute(button.Focus);
            });
        }

        private void Update()
        {
            var time = Time.unscaledTime;
            CrescendoDecorations.UpdateDecorationTime(time);
            if (_transition.IsOpen && _overlay.style.visibility.value != Visibility.Hidden && _resume.focusController?.focusedElement == null)
            {
                if (_settingsView.IsOpen) _settingsView.Audio.Focus();
                else if (!_settingsView.IsVisible) _resume.Focus();
            }
            _focusNote.Update(time);
        }

        private void BindSelectionFeedback()
        {
            // Observe the same actions that drive UI Toolkit without handling the menu input twice.
            var module = EventSystem.current?.GetComponent<InputSystemUIInputModule>();
            var actions = InputSystem.actions;
            _moveAction = module?.move?.action ?? actions?.FindAction("UI/Navigate");
            _submitAction = module?.submit?.action ?? actions?.FindAction("UI/Submit");
            _clickAction = module?.leftClick?.action ?? actions?.FindAction("UI/Click");
            if (_moveAction != null)
            {
                _moveAction.performed += TrackMove;
                _moveAction.canceled += TrackMove;
            }
            if (_submitAction != null) _submitAction.performed += TrackSubmit;
            if (_clickAction != null) _clickAction.performed += TrackClick;

            _card.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            _card.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            _card.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);

            _playerBadge = new VisualElement { name = "pause-player-feedback", pickingMode = PickingMode.Ignore };
            var style = _playerBadge.style;
            style.position = Position.Absolute;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.width = style.height = BadgeSize;
            style.borderTopLeftRadius = style.borderTopRightRadius =
                style.borderBottomLeftRadius = style.borderBottomRightRadius = BadgeSize * 0.5f;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 2.5f;
            style.backgroundColor = tuning.theme.BasePlum;
            style.overflow = Overflow.Hidden;
            style.visibility = Visibility.Hidden;
            _card.Add(_playerBadge);

            _instrument = new Image { name = "pause-player-instrument", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _instrument.style.width = _instrument.style.height = 25f;
            _playerBadge.Add(_instrument);
            _playerNumber = new Label { pickingMode = PickingMode.Ignore };
            CrescendoDecorations.StyleText(_playerNumber, tuning.theme.Label, tuning.theme.Cream);
            _playerBadge.Add(_playerNumber);
        }

        private void TrackMove(InputAction.CallbackContext context) => _moveDevice = context.control.device;
        private void TrackSubmit(InputAction.CallbackContext context) => _submitDevice = context.control.device;
        private void TrackClick(InputAction.CallbackContext context) => _clickDevice = context.control.device;

        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            if (GetOption(evt.target as VisualElement) == null) return;
            if (evt.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous)
            {
                // Tab is dispatched by UI Toolkit separately from the Navigate action.
                foreach (var player in gameManager.Players)
                {
                    if (!player || !player.TryGetComponent(out PlayerInput input)) continue;
                    foreach (var device in input.devices)
                        if (device is Keyboard keyboard && keyboard.tabKey.wasPressedThisFrame)
                        {
                            _pendingMove = keyboard;
                            return;
                        }
                }
                return;
            }

            _pendingMove = _moveDevice;
        }

        private void OnNavigationSubmit(NavigationSubmitEvent evt) =>
            ShowSelectionFeedback(GetOption(evt.target as VisualElement), _submitDevice);

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == 0 && evt.pointerId == PointerId.mousePointerId && _clickDevice is Mouse)
                ShowSelectionFeedback(GetOption(evt.target as VisualElement), _clickDevice);
        }

        private Button GetOption(VisualElement element)
        {
            if (element == null || !_card.Contains(element)) return null;
            for (; element != null && element != _card; element = element.parent)
                if (element is Button button && button.enabledInHierarchy && button.ClassListContains("crescendo-menu-button"))
                    return button;
            return null;
        }

        private void ShowSelectionFeedback(Button option, InputDevice device)
        {
            if (option == null || device == null || !_transition.IsOpen || !gameManager.IsGamePaused) return;

            // The UI uses a shared action map, but each physical device belongs to a joined player.
            var user = InputUser.FindUserPairedToDevice(device);
            if (!user.HasValue) return;
            foreach (var player in gameManager.Players)
            {
                if (!player || !player.TryGetComponent(out PlayerInput input) || input.user.id != user.Value.id) continue;
                _pendingMove = null;
                var tint = player.CharacterTint;
                var style = _playerBadge.style;
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = tint;
                _instrument.image = player.Character?.Portrait;
                _instrument.style.display = _instrument.image != null ? DisplayStyle.Flex : DisplayStyle.None;
                _playerNumber.text = $"P{player.PlayerIndex + 1}";
                _playerNumber.style.display = _instrument.image == null ? DisplayStyle.Flex : DisplayStyle.None;
                _feedbackOption = option;
                _badgeShownAt = Time.unscaledTime;
                style.visibility = Visibility.Visible;
                style.opacity = 1f;
                style.scale = new Scale(new Vector3(1.12f, 1.12f, 1f));
                PositionBadge(option);
                return;
            }
        }

        private void LateUpdate()
        {
            if (_pendingMove != null)
            {
                var device = _pendingMove;
                _pendingMove = null;
                ShowSelectionFeedback(GetOption(_card.focusController?.focusedElement as VisualElement), device);
            }

            if (_feedbackOption == null) return;
            var age = Time.unscaledTime - _badgeShownAt;
            if (age >= 0.65f)
            {
                HideSelectionFeedback();
                return;
            }

            var scale = Mathf.SmoothStep(1.12f, 1f, age / 0.16f);
            PositionBadge(_feedbackOption);
            _playerBadge.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _playerBadge.style.opacity = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 0.65f, age));
        }

        private void HideSelectionFeedback()
        {
            _pendingMove = null;
            _feedbackOption = null;
            if (_playerBadge != null) _playerBadge.style.visibility = Visibility.Hidden;
        }

        private void PositionBadge(Button option)
        {
            var bounds = option.worldBound;
            var anchor = _card.WorldToLocal(new Vector2(bounds.xMax, bounds.center.y));
            _playerBadge.style.left = anchor.x - BadgeSize - 12f;
            _playerBadge.style.top = anchor.y - BadgeSize * 0.5f;
        }

        private IEnumerator CaptureBackdrop()
        {
            // capture after the gameplay and HUD render, while the pause overlay is hidden.
            yield return new WaitForEndOfFrame();

            var width = Screen.width;
            var height = Screen.height;
            var capture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            capture.filterMode = FilterMode.Bilinear;
            capture.wrapMode = TextureWrapMode.Clamp;
            var blur = new Material(tuning.pauseBlurShader);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(capture);
                _blurredFrame = new RenderTexture(Mathf.Max(1, width / 3), Mathf.Max(1, height / 3), 0, RenderTextureFormat.ARGB32)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Pause backdrop"
                };

                var radius = tuning.pauseBlurRadius * height / 1080f;
                blur.SetVector("_BlurRadiusUV", new Vector4(radius / width, radius / height, 0f, 0f));
                Graphics.Blit(capture, _blurredFrame, blur);
                _backdrop.image = _blurredFrame;
            }
            finally
            {
                Destroy(blur);
                RenderTexture.ReleaseTemporary(capture);
                _capture = null;
                _overlay.style.visibility = Visibility.Visible;
                Open();
            }
        }

        private void OnDisable()
        {
            if (_settingsView?.IsVisible == true) VolumeSettings.Save();
            _settingsView = null;
            _settingsClosedFrame = -1;
            if (_moveAction != null)
            {
                _moveAction.performed -= TrackMove;
                _moveAction.canceled -= TrackMove;
            }
            if (_submitAction != null) _submitAction.performed -= TrackSubmit;
            if (_clickAction != null) _clickAction.performed -= TrackClick;
            _card?.UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            _card?.UnregisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            _card?.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _moveDevice = _submitDevice = _clickDevice = null;
            HideSelectionFeedback();

            if (_capture != null)
            {
                StopCoroutine(_capture);
                _capture = null;
            }
            if (_blurredFrame == null) return;
            _backdrop.image = null;
            _blurredFrame.Release();
            Destroy(_blurredFrame);
            _blurredFrame = null;
        }
    }
}
