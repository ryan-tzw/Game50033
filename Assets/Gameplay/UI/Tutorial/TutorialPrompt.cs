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
        [SerializeField] private LobbyAudio lobbyAudio;

        private VoteBoard _board;
        private VisualElement _overlay, _card;
        private Image _backdrop;
        private Coroutine _capture;
        private RenderTexture _blurredFrame;
        private CrescendoPanelTransition _transition;
        private int _openedFrame;
        private float _resolveAt = -1f;
        private int _winner;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _overlay = root.Q("tutorial-overlay");
            _backdrop = root.Q<Image>("tutorial-backdrop");
            _card = root.Q("tutorial-container");

            _openedFrame = Time.frameCount;
            _resolveAt = -1f;
            StyleScreen(root);
            _transition = new CrescendoPanelTransition(_card, tuning.decorations.transitions, tuning.theme.Coral);
            _transition.Reset(false);

            if (_backdrop != null && tuning.pauseBlurShader != null && tuning.pauseBlurRadius > 0f && !Application.isBatchMode)
            {
                _overlay.style.visibility = Visibility.Hidden;
                _capture = StartCoroutine(CaptureBackdrop());
            }
            else Open();
        }

        internal void Open()
        {
            _card.SetEnabled(true);
            if (_capture == null) _transition.SetVisible(true);
        }

        internal void Close()
        {
            _card.SetEnabled(false);
            _transition.SetVisible(false, afterClose: () => gameObject.SetActive(false));
        }

        private void StyleScreen(VisualElement root)
        {
            var controls = new CrescendoMenuControls(tuning);
            var theme = tuning.theme;

            controls.DecorateCard(_card, root.Q("tutorial-options"));

            var title = root.Q<Label>("tutorial-title");
            if (gameManager.IsTutorialSkipVote) title.text = "Skip the tutorial?";
            controls.StyleHeading(title);
            controls.StyleText(root.Q<Label>("vote-instructions"), theme.Body, theme.MutedText, 16f);

            var skipVote = gameManager.IsTutorialSkipVote;
            _board = new VoteBoard(root, theme, tuning.decorations,
                onConfirmed: () => lobbyAudio?.PlayConfirm(), allowUnconfirm: true);
            // skip vote starts on No and a tie keeps the tutorial going
            _board.Open("Yes", "No", skipVote ? 1 : 0, skipVote ? 1 : 0);
        }

        private void Update()
        {
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            if (!gameManager.IsTutorialPromptOpen || _capture != null || Time.frameCount <= _openedFrame) return;

            // let the last confirm cue finish before moving on
            if (_resolveAt < 0f)
            {
                _winner = _board.Update(gameManager.Players);
                if (_winner < 0) return;
                _resolveAt = Time.unscaledTime + (lobbyAudio ? lobbyAudio.ConfirmLength : 0f);
            }
            if (Time.unscaledTime < _resolveAt) return;

            _resolveAt = -1f;
            var skip = gameManager.IsTutorialSkipVote ? _winner == 0 : _winner == 1;
            if (skip) gameManager.SkipTutorial();
            else gameManager.StartTutorial();
        }

        internal static void BindPlayerIcon(VisualElement row, Label number, Player player)
        {
            var tint = player.CharacterTint;

            number.style.color = tint;

            var icon = row.Q<Image>(className: "tutorial-player-icon");

            icon.image = player.Character != null ? player.Character.Portrait : null;
            icon.style.borderTopColor = icon.style.borderBottomColor =
                icon.style.borderLeftColor = icon.style.borderRightColor = tint;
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
