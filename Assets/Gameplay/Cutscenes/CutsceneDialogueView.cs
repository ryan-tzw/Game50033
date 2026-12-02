namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// The cutscene's screen overlay: letterbox bars, the dialogue box with a coloured name tag, the
    /// hold-to-skip meter and a full-screen fade. Presentation only; <see cref="CutscenePlayer"/> drives it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CutsceneDialogueView : MonoBehaviour
    {
        // remaining characters stay laid out but invisible, so words don't jump lines as they type out.
        private const string HiddenTag = "<alpha=#00>";

        private VisualElement _dialogue;
        private Label _speaker;
        private Label _line;
        private VisualElement _continue;
        private VisualElement _skip;
        private VisualElement _skipFill;
        private VisualElement _fade;
        private string _text = string.Empty;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _dialogue = root.Q("dialogue");
            _speaker = root.Q<Label>("speaker");
            _line = root.Q<Label>("line");
            _continue = root.Q("continue");
            _skip = root.Q("skip");
            _skipFill = root.Q("skip-fill");
            _fade = root.Q("fade");
            if (_dialogue == null || _speaker == null || _line == null || _continue == null || _skip == null
                || _skipFill == null || _fade == null)
            {
                Debug.LogError("CutsceneDialogueView could not find its elements in the UXML.", this);
                enabled = false;
                return;
            }

            HideLine();
        }

        public void ShowLine(string speaker, Color color, string text)
        {
            if (_dialogue == null) return;
            _text = text ?? string.Empty;
            _speaker.text = speaker;
            _speaker.style.backgroundColor = color;
            _dialogue.style.display = DisplayStyle.Flex;
            SetVisibleCharacters(0);
        }

        public void SetVisibleCharacters(int count)
        {
            if (_line == null) return;
            count = Mathf.Clamp(count, 0, _text.Length);
            _line.text = count >= _text.Length ? _text : _text.Substring(0, count) + HiddenTag + _text.Substring(count);
            _continue.style.visibility = count >= _text.Length ? Visibility.Visible : Visibility.Hidden;
        }

        public int LineLength => _text.Length;

        public void HideLine()
        {
            if (_dialogue != null) _dialogue.style.display = DisplayStyle.None;
        }

        public void SetSkipProgress(float progress)
        {
            if (_skipFill == null) return;
            _skipFill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);
            _skip.EnableInClassList("skip--holding", progress > 0f);
        }

        public void SetFade(float alpha)
        {
            if (_fade != null) _fade.style.opacity = Mathf.Clamp01(alpha);
        }
    }
}
