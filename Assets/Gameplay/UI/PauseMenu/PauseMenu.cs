namespace Game50033
{
    using System.Collections;
    using UnityEngine;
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

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _overlay = root.Q("pause-overlay");
            _backdrop = root.Q<Image>("pause-backdrop");
            _resume = root.Q<Button>("resume");
            var retry = root.Q<Button>("retry-encounter");
            var restart = root.Q<Button>("restart");
            var quit = root.Q<Button>("quit");

            _focusNote = StyleScreen(root, tuning);
            _card = root.Q("pause-card");
            _transition = new CrescendoPanelTransition(_card, tuning.decorations.transitions, tuning.theme.Coral);
            _transition.Reset(false);
            _resume.clicked += gameManager.TogglePauseMenu;
            retry.style.display = gameManager.CanRetryEncounter ? DisplayStyle.Flex : DisplayStyle.None;
            retry.clicked += gameManager.RetryEncounter;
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
            _card.SetEnabled(true);
            if (_capture != null) return;
            _transition.SetVisible(true);
            _resume.schedule.Execute(_resume.Focus);
        }

        internal void Close()
        {
            _card.SetEnabled(false);
            _transition.SetVisible(false, afterClose: () => gameObject.SetActive(false));
        }

        internal static CrescendoMenuControls.FloatingNote StyleScreen(VisualElement root, MainMenuTuning tuning)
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
            controls.StyleButton(root.Q<Button>("quit"), "house");
            options.Add(InputPromptGlyphs.Navigation(tuning.theme, false, "Move"));
            return controls.AddFloatingNote(card);
        }

        private void Update()
        {
            var time = Time.unscaledTime;
            CrescendoDecorations.UpdateDecorationTime(time);
            if (_transition.IsOpen && _overlay.style.visibility.value != Visibility.Hidden && _resume.focusController?.focusedElement == null)
                _resume.Focus();
            _focusNote.Update(time);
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
