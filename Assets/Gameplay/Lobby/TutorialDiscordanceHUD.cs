namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TutorialDiscordanceHUD : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private TutorialCombatTracker tracker;
        [SerializeField] private BossEncounterHUD presentation;

        private VisualElement _root;
        private bool _visible;

        private void OnEnable()
        {
            var root = document.rootVisualElement;
            if (root != _root)
            {
                _root = root;
                presentation.BindTutorial(root, tracker);
            }
            tracker.DiscordanceChanged += UpdateValue;
            tracker.DiscordanceLevelChanged += presentation.TrackerLevelChanged;
            tracker.ResonanceReduced += presentation.TrackerResonanceReduced;
            presentation.ShowTutorial(_visible);
        }

        private void OnDisable()
        {
            tracker.DiscordanceChanged -= UpdateValue;
            tracker.DiscordanceLevelChanged -= presentation.TrackerLevelChanged;
            tracker.ResonanceReduced -= presentation.TrackerResonanceReduced;
            Hide();
        }

        public bool Animating => presentation.TutorialIntroAnimating;

        public void Show()
        {
            _visible = true;
            presentation.ShowTutorialIntro();
        }

        public void MoveToHud() => presentation.MoveTutorialIntro();

        public void Hide()
        {
            _visible = false;
            presentation.ShowTutorial(false);
        }

        private void UpdateValue(float value) => presentation.SetDiscordance(value, tracker.DiscordanceMax);

        private void Update()
        {
            if (_visible) presentation.PresentTutorial(tracker);
        }
    }
}
