using UnityEngine;
using UnityEngine.UIElements;

namespace Game50033.Examples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class BossAshPlayground : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        [SerializeField] private SpriteRenderer previewSprite;
        [SerializeField] private MeshRenderer previewGround;
        [SerializeField] private Sprite blackBoltFrame;
        [SerializeField] private Sprite valentinoFrame;
        [SerializeField] private Material blackBoltGround;
        [SerializeField] private Material valentinoGround;
        [SerializeField] private FinalStrikeTuning blackBoltTuning;
        [SerializeField] private FinalStrikeTuning valentinoTuning;

        private const float PosePreviewSeconds = 0.45f;
        private const float LoopPauseSeconds = 0.55f;

        private VisualElement _toolbar;
        private Button _pauseButton;
        private Toggle _loop;
        private BossAshDissolve _ash;
        private FinalStrikeTuning _tuning;
        private float _age;
        private bool _paused;

        private void OnEnable()
        {
            _toolbar = new VisualElement { name = "ash-preview-controls" };
            _toolbar.style.flexDirection = FlexDirection.Row;
            _toolbar.style.flexWrap = Wrap.Wrap;
            _toolbar.style.alignItems = Align.Center;
            _toolbar.style.marginTop = 16;
            _toolbar.style.marginLeft = 16;
            GetComponent<UIDocument>().rootVisualElement.Add(_toolbar);

            AddButton("black-bolt", "Black Bolt", () => Select(blackBoltFrame, blackBoltGround, blackBoltTuning));
            AddButton("valentino", "Valentino", () => Select(valentinoFrame, valentinoGround, valentinoTuning));
            AddButton("replay", "Replay", Replay);
            _pauseButton = AddButton("pause", "Pause", () =>
            {
                _paused = !_paused;
                _pauseButton.text = _paused ? "Resume" : "Pause";
            });
            _loop = new Toggle("Loop") { name = "loop", value = true };
            _toolbar.Add(_loop);

#if UNITY_EDITOR
            AddButton("select-tuning", "Select Tuning", () =>
            {
                UnityEditor.Selection.activeObject = _tuning;
                UnityEditor.EditorGUIUtility.PingObject(_tuning);
            });
#endif

            Select(blackBoltFrame, blackBoltGround, blackBoltTuning);
        }

        private Button AddButton(string name, string label, System.Action action)
        {
            var button = new Button(action) { name = name, text = label };
            _toolbar.Add(button);
            return button;
        }

        private void Select(Sprite frame, Material ground, FinalStrikeTuning tuning)
        {
            previewSprite.sprite = frame;
            previewGround.sharedMaterial = ground;
            _tuning = tuning;
            Replay();
        }

        private void Replay()
        {
            _ash?.Dispose();
            _ash = null;
            _age = -PosePreviewSeconds;
            _paused = false;
            _pauseButton.text = "Pause";
        }

        private void Update()
        {
            if (_paused || !_tuning) return;

            _age += Time.unscaledDeltaTime;
            if (_age < 0f) return;

            _ash ??= new BossAshDissolve(previewSprite, _tuning, previewCamera);
            _ash.Draw(Mathf.Min(_age, _ash.EndTime));
            if (_loop.value && _age >= _ash.EndTime + LoopPauseSeconds) Replay();
        }

        private void OnDisable()
        {
            _ash?.Dispose();
            _ash = null;
            _toolbar?.RemoveFromHierarchy();
        }
    }
}
