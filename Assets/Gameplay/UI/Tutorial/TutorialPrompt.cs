namespace Game50033
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.UIElements;

    [RequireComponent(typeof(UIDocument))]
    public sealed class TutorialPrompt : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private MainMenuTuning tuning;

        private VisualElement _overlay;
        private Image _backdrop;
        private Button _skip;
        private Button _yes;
        private CrescendoMenuControls.FloatingNote _focusNote;
        private Coroutine _capture;
        private RenderTexture _blurredFrame;
        private CrescendoPanelTransition _transition;
        private VisualElement _card;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _overlay = root.Q("tutorial-overlay");
            _backdrop = root.Q<Image>("tutorial-backdrop");   // optional: only needed for the blur
            _card = root.Q("tutorial-container");
            _skip = root.Q<Button>("skip-button");
            _yes = root.Q<Button>("yes-button");

            _focusNote = StyleScreen(root);
            _transition = new CrescendoPanelTransition(_card, tuning.decorations.transitions, tuning.theme.Coral);
            _transition.Reset(false);

            _skip.clicked += gameManager.SkipTutorial;
            _yes.clicked += gameManager.StartTutorial;

            // blur only if there's a backdrop image to show it on
            if (_backdrop != null && tuning.pauseBlurShader != null && tuning.pauseBlurRadius > 0f && !Application.isBatchMode)
            {
                _overlay.style.visibility = Visibility.Hidden;
                _capture = StartCoroutine(CaptureBackdrop());
            }
            else
            {
                // same timing as the pause menu: open once this frame has finished, not inside OnEnable
                _capture = StartCoroutine(OpenAtEndOfFrame());
            }
        }

        private IEnumerator OpenAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            _capture = null;
            Open();
        }

        internal void Open()
        {
            _card.SetEnabled(true);
            if (_capture != null) return;
            _transition.SetVisible(true);
            _yes.schedule.Execute(_yes.Focus);
        }

        internal void Close()
        {
            _card.SetEnabled(false);
            _transition.SetVisible(false, afterClose: () => gameObject.SetActive(false));
        }

        // same styling as the pause menu, but with the tutorial's own element names
        private CrescendoMenuControls.FloatingNote StyleScreen(VisualElement root)
        {
            var controls = new CrescendoMenuControls(tuning);
            var options = root.Q("tutorial-options");
            var card = root.Q("tutorial-container");
            controls.DecorateCard(card, options);
            controls.StyleHeading(root.Q<Label>("tutorial-title"));
            controls.StyleButton(root.Q<Button>("yes-button"), "play");
            controls.StyleButton(root.Q<Button>("skip-button"), "arrow-left");
            if (options != null) options.Add(InputPromptGlyphs.Navigation(tuning.theme, false, "Move"));
            return controls.AddFloatingNote(card);
        }

        private void Update()
        {
            var time = Time.unscaledTime;
            CrescendoDecorations.UpdateDecorationTime(time);
            if (_transition.IsOpen && _overlay.style.visibility.value != Visibility.Hidden && _yes.focusController?.focusedElement == null)
                _yes.Focus();
            _focusNote.Update(time);
        }

        private IEnumerator CaptureBackdrop()
        {
            // capture after the gameplay and HUD render, while the prompt is hidden.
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
                    name = "Tutorial backdrop"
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
            // remove the clicks added in OnEnable, so reopening doesn't fire them twice
            if (_skip != null) _skip.clicked -= gameManager.SkipTutorial;
            if (_yes != null) _yes.clicked -= gameManager.StartTutorial;

            if (_capture != null)
            {
                StopCoroutine(_capture);
                _capture = null;
            }
            if (_blurredFrame == null) return;
            if (_backdrop != null) _backdrop.image = null;
            _blurredFrame.Release();
            Destroy(_blurredFrame);
            _blurredFrame = null;
        }
    }
}