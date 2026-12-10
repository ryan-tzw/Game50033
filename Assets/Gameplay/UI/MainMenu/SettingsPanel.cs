namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    internal sealed class SettingsPanel
    {
        private readonly Button[] _buttons;
        private readonly VisualElement[] _pages;
        private readonly VisualElement[][] _rows;
        private readonly Button _back;
        private readonly VisualElement _adjustHint;
        private readonly float _volumeStep;
        private int _selected;

        private readonly VisualElement _host;
        private readonly CrescendoPanelTransition _transition;

        internal Button Audio => _buttons[0];
        internal Button Back => _back;
        internal bool IsVisible => _host.style.display == DisplayStyle.Flex;
        internal bool IsOpen => _transition.IsOpen;

        internal void Open()
        {
            Select(0);
            _host.SetEnabled(true);
            _host.style.display = DisplayStyle.Flex;
            _transition.SetVisible(true);
            Audio.schedule.Execute(() => { if (IsOpen) Audio.Focus(); });
        }

        internal void Close(System.Action closed)
        {
            _host.SetEnabled(false);
            _transition.SetVisible(false, afterClose: () =>
            {
                _host.style.display = DisplayStyle.None;
                closed?.Invoke();
            });
        }

        internal void Hide()
        {
            _transition.Reset(false);
            _host.style.display = DisplayStyle.None;
        }

        internal void ShowPreview()
        {
            _host.style.display = DisplayStyle.Flex;
            _transition.Reset(true);
        }

        internal SettingsPanel(VisualElement root, VisualElement adjustHint, CrescendoMenuControls controls, MainMenuTuning tuning, bool persist = true)
        {
            _host = root;
            _adjustHint = adjustHint;
            var panel = root.Q("settings-panel");
            controls.DecorateCard(panel, root.Q("settings-options"));
            controls.StyleHeading(root.Q<Label>("settings-title"));
            _back = root.Q<Button>("back");
            controls.StyleButton(_back, "arrow-left");
            _transition = new CrescendoPanelTransition(panel, tuning.decorations.transitions, tuning.theme.Coral);
            Hide();

            BindSlider("master", VolumeSettings.Channel.Master, .8f);
            BindSlider("music", VolumeSettings.Channel.Music, .65f);
            BindSlider("sfx", VolumeSettings.Channel.Sfx, .9f);
            _volumeStep = tuning.volumeStep;
            _buttons = root.Q("settings-tabs").Query<Button>().ToList().ToArray();
            _pages = new VisualElement[_buttons.Length];
            _rows = new VisualElement[_buttons.Length][];
            var fontSize = tuning.decorations.typography.menuOption.size;
            for (var i = 0; i < _buttons.Length; i++)
            {
                var index = i;
                var button = _buttons[i];
                controls.AddHighlight(button);
                controls.StyleText(button, tuning.theme.Body, tuning.theme.Cream, fontSize);
                button.clicked += () => Select(index);
                var page = _pages[i] = root.Q(button.name + "-options");
                _rows[i] = page.Query<VisualElement>(className: "settings-control").ToList().ToArray();
            }

            BindToggle("skip-intro", () => GameplaySettings.SkipIntro, value => GameplaySettings.SkipIntro = value);
            BindToggle("skip-tutorial", () => GameplaySettings.SkipTutorialPrompt, value => GameplaySettings.SkipTutorialPrompt = value);
            root.Q("settings-options").RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            Select(0);

            void BindSlider(string name, VolumeSettings.Channel channel, float previewValue)
            {
                var slider = root.Q<Slider>(name + "-volume");
                var label = root.Q<Label>(name + "-value");
                controls.StyleSlider(slider, label);
                slider.SetValueWithoutNotify(persist ? VolumeSettings.Get(channel) : previewValue);
                label.text = $"{Mathf.RoundToInt(slider.value * 100f)}%";
                slider.RegisterValueChangedCallback(evt =>
                {
                    if (persist) VolumeSettings.Set(tuning.mixer, channel, evt.newValue);
                    label.text = $"{Mathf.RoundToInt(evt.newValue * 100f)}%";
                });
            }

            void BindToggle(string name, System.Func<bool> read, System.Action<bool> write)
            {
                var toggle = root.Q<Toggle>(name);
                controls.AddHighlight(toggle);
                controls.StyleText(toggle.labelElement, tuning.theme.Body, tuning.theme.Cream, fontSize);
                if (persist) toggle.SetValueWithoutNotify(read());

                var state = new Label { pickingMode = PickingMode.Ignore };
                state.AddToClassList("settings-toggle-state");
                controls.StyleText(state, tuning.theme.Body, tuning.theme.Cream, fontSize);
                toggle.Add(state);
                UpdateState(toggle.value);
                toggle.RegisterValueChangedCallback(evt =>
                {
                    UpdateState(evt.newValue);
                    if (persist) write(evt.newValue);
                });

                void UpdateState(bool value)
                {
                    state.text = value ? "On" : "Off";
                    state.style.color = value ? tuning.theme.Coral : tuning.theme.Cream;
                }
            }
        }

        private void Select(int index)
        {
            _selected = index;
            for (var i = 0; i < _buttons.Length; i++)
            {
                var selected = i == index;
                _buttons[i].EnableInClassList("settings-category--selected", selected);
                _pages[i].style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_adjustHint != null)
                _adjustHint.style.display = _pages[index].name == "audio-options" ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Navigate(NavigationMoveEvent evt)
        {
            if (evt.target is not VisualElement target) return;
            var direction = evt.direction;
            var horizontalStep = direction == NavigationMoveEvent.Direction.Left ? -1
                : direction == NavigationMoveEvent.Direction.Right ? 1 : 0;
            var category = System.Array.IndexOf(_buttons, target);
            var rows = _rows[_selected];
            VisualElement next = null;
            if (category >= 0)
            {
                if (horizontalStep != 0)
                {
                    var index = Mathf.Clamp(category + horizontalStep, 0, _buttons.Length - 1);
                    Select(index);
                    next = _buttons[index];
                }
                else if (direction == NavigationMoveEvent.Direction.Down)
                {
                    Select(category);
                    next = _rows[category][0];
                }
                else if (direction == NavigationMoveEvent.Direction.Up)
                    next = _buttons[category];
            }
            else if (target == _back && direction == NavigationMoveEvent.Direction.Up)
                next = rows[^1];
            else
            {
                var row = System.Array.FindIndex(rows, control => control == target || control.Contains(target));
                if (row < 0) return;
                if (direction == NavigationMoveEvent.Direction.Up)
                    next = row == 0 ? _buttons[_selected] : rows[row - 1];
                else if (direction == NavigationMoveEvent.Direction.Down)
                    next = row + 1 < rows.Length ? rows[row + 1] : _back;
                else if (horizontalStep != 0)
                {
                    if (rows[row] is Slider slider)
                        slider.value = Mathf.Clamp01(Mathf.Round(slider.value / _volumeStep + horizontalStep) * _volumeStep);
                    next = rows[row];
                }
            }
            if (next == null) return;
            // Skip Unity's spatial focus move while the selected page lays out.
            target.focusController.IgnoreEvent(evt);
            next.schedule.Execute(next.Focus);
            evt.StopImmediatePropagation();
        }
    }
}
