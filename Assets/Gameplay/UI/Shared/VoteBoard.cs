namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.UIElements;

    // two option vote that resolves once every connected player confirms
    internal sealed class VoteBoard
    {
        private const int MaxPlayers = 4;

        private struct Vote
        {
            public Player Player;
            public PlayerInput Input;
            public bool Right;
            public bool Confirmed;
            public bool ConfirmReleased;
            public bool MouseReleased;
        }

        private readonly Vote[] _votes = new Vote[MaxPlayers];
        private readonly VisualElement[] _icons = new VisualElement[MaxPlayers];
        private readonly Label[] _checks = new Label[MaxPlayers];
        private readonly VisualElement _board, _leftOption, _rightOption;
        private readonly Label _leftLabel, _rightLabel;
        private readonly bool _playerMap;
        private readonly bool _allowUnconfirm;
        private readonly Action _onConfirmed, _onRejected;
        private int _start;
        private int _tie;

        public int ConfirmedCount { get; private set; }
        public int ParticipantCount { get; private set; }

        // a player moved their pick to the other option
        public event Action Moved;

        public VoteBoard(VisualElement root, CrescendoUiTheme theme, CrescendoUiPlaygroundTuning decorations, bool playerMap = false,
            Action onConfirmed = null, Action onRejected = null, bool allowUnconfirm = false)
        {
            _board = root.Q("vote-board");
            _leftOption = root.Q("vote-left-option");
            _rightOption = root.Q("vote-right-option");
            _leftLabel = _leftOption.Q<Label>();
            _rightLabel = _rightOption.Q<Label>();
            _playerMap = playerMap;
            _allowUnconfirm = allowUnconfirm;
            _onConfirmed = onConfirmed;
            _onRejected = onRejected;

            DecorateOption(_leftOption, _leftLabel, theme, decorations);
            DecorateOption(_rightOption, _rightLabel, theme, decorations);
            for (var i = 0; i < MaxPlayers; i++)
            {
                _icons[i] = root.Q($"vote-icon-p{i + 1}");
                _checks[i] = _icons[i].Q<Label>(className: "vote-check");
                StyleText(_icons[i].Q<Label>(className: "vote-number"), theme.Numbers, theme.Cream, 20f);
                StyleText(_checks[i], theme.Numbers, theme.BasePlum, 16f);
                _icons[i].style.display = DisplayStyle.None;
            }
        }

        private static void DecorateOption(VisualElement option, Label label, CrescendoUiTheme theme,
            CrescendoUiPlaygroundTuning decorations)
        {
            CrescendoMenuControls.AddHighlight(option, theme, decorations);
            StyleText(label, theme.Body, theme.Cream, decorations.typography.menuOption.size);
        }

        private static void StyleText(VisualElement element, CrescendoUiTheme.Typography role, Color color, float size)
        {
            CrescendoDecorations.StyleText(element, role, color);
            element.style.fontSize = size;
        }

        // start over with new labels
        public void Open(string left, string right, int start, int tie)
        {
            _leftLabel.text = left;
            _rightLabel.text = right;
            _start = start;
            _tie = tie;
            Array.Clear(_votes, 0, _votes.Length);
            ConfirmedCount = 0;
            ParticipantCount = 0;
            StyleOption(_leftOption, false, false);
            StyleOption(_rightOption, false, false);
        }

        // confirm only counts again after everyone lets go of it
        public void RequireRelease()
        {
            for (var i = 0; i < MaxPlayers; i++)
            {
                _votes[i].ConfirmReleased = false;
                _votes[i].MouseReleased = false;
            }
        }

        // winning option once everyone confirmed or -1 until then
        public int Update(IReadOnlyList<Player> players)
        {
            var present = 0;
            var connected = 0;
            var confirmed = 0;
            var leftVotes = 0;
            var rightVotes = 0;
            var leftPicked = false;
            var rightPicked = false;

            foreach (var player in players)
            {
                if (!player || player.PlayerIndex < 0 || player.PlayerIndex >= MaxPlayers) continue;

                var index = player.PlayerIndex;
                present |= 1 << index;
                ref var vote = ref _votes[index];
                if (vote.Player != player)
                {
                    vote = new Vote { Player = player, Input = player.GetComponent<PlayerInput>(), Right = _start == 1 };
                    TutorialPrompt.BindPlayerIcon(_icons[index], _icons[index].Q<Label>(className: "vote-number"), player);
                    _icons[index].Q<Image>(className: "tutorial-player-icon").tintColor = player.CharacterTint;
                }

                var available = TutorialCombatTracker.IsConnected(vote.Input)
                    && (_playerMap ? player.HasActiveInput : vote.Input.currentActionMap?.name == "UI");
                if (available)
                {
                    connected++;
                    var wasConfirmed = vote.Confirmed;
                    if (!vote.Confirmed || _allowUnconfirm) Read(ref vote);
                    if (vote.Confirmed && !wasConfirmed) PopIcon(_icons[index]);
                    if (vote.Right) rightPicked = true;
                    else leftPicked = true;
                    if (vote.Confirmed)
                    {
                        confirmed++;
                        if (vote.Right) rightVotes++;
                        else leftVotes++;
                    }
                }
                else
                {
                    vote.Confirmed = false;
                    vote.ConfirmReleased = false;
                    vote.MouseReleased = false;
                }

                var icon = _icons[index];
                icon.style.display = DisplayStyle.Flex;
                icon.style.opacity = available ? 1f : .35f;
                _checks[index].style.display = vote.Confirmed ? DisplayStyle.Flex : DisplayStyle.None;
            }

            for (var i = 0; i < MaxPlayers; i++)
            {
                if ((present & (1 << i)) != 0) continue;
                _votes[i] = default;
                _icons[i].style.display = DisplayStyle.None;
            }

            ConfirmedCount = confirmed;
            ParticipantCount = connected;
            PlaceIcons(present);
            StyleOption(_leftOption, leftPicked, leftVotes > 0);
            StyleOption(_rightOption, rightPicked, rightVotes > 0);
            if (connected == 0 || confirmed != connected) return -1;
            if (leftVotes > rightVotes) return 0;
            if (rightVotes > leftVotes) return 1;
            if (_tie >= 0) return _tie;

            // a negative tie option sends everyone back to vote again
            for (var i = 0; i < MaxPlayers; i++)
            {
                _votes[i].Confirmed = false;
                _checks[i].style.display = DisplayStyle.None;
            }
            RequireRelease();
            ConfirmedCount = 0;
            StyleOption(_leftOption, leftPicked, false);
            StyleOption(_rightOption, rightPicked, false);
            Shake();
            _onRejected?.Invoke();
            return -1;
        }

        // side to side wobble that settles back to rest
        private void Shake()
        {
            float[] offsets = { -12f, 12f, -8f, 8f, -4f, 0f };
            for (var i = 0; i < offsets.Length; i++)
            {
                var x = offsets[i];
                _board.schedule.Execute(() => _board.style.translate = new Translate(x, 0f)).StartingIn(i * 45);
            }
        }

        private static void StyleOption(VisualElement option, bool selected, bool confirmed)
        {
            option.EnableInClassList("vote-option--active", selected);
            option.EnableInClassList("vote-option--confirmed", confirmed);
        }

        // bounce through the pop class and let the owner play its confirm cue
        private void PopIcon(VisualElement icon)
        {
            icon.AddToClassList("vote-icon--pop");
            icon.schedule.Execute(() => icon.RemoveFromClassList("vote-icon--pop")).StartingIn(140);
            _onConfirmed?.Invoke();
        }

        private void PlaceIcons(int present)
        {
            var inLeft = 0;
            var inRight = 0;
            for (var i = 0; i < MaxPlayers; i++)
            {
                if ((present & (1 << i)) == 0) continue;
                if (_votes[i].Right) inRight++;
                else inLeft++;
            }

            var seenLeft = 0;
            var seenRight = 0;
            for (var i = 0; i < MaxPlayers; i++)
            {
                if ((present & (1 << i)) == 0) continue;
                var right = _votes[i].Right;
                var count = right ? inRight : inLeft;
                var slot = right ? seenRight++ : seenLeft++;
                var x = (slot - (count - 1) * .5f) * 68f;
                _icons[i].style.left = Length.Percent(right ? 75f : 25f);
                _icons[i].style.translate = new Translate(x, 0f);
            }
        }

        private void Read(ref Vote vote)
        {
            float navigation;
            bool held, pressed;
            if (_playerMap)
            {
                navigation = vote.Player.ResultsNavigation.x;
                held = vote.Player.SpecialHeld;
                pressed = vote.Player.SpecialPressedThisFrame;
            }
            else
            {
                var map = vote.Input.currentActionMap;
                navigation = map.FindAction("Navigate").ReadValue<Vector2>().x;
                var submit = map.FindAction("Submit");
                held = submit.IsPressed();
                pressed = submit.WasPressedThisFrame();
            }

            if (ReadMouseVote(ref vote)) return;
            if (!vote.Confirmed && Mathf.Abs(navigation) >= .5f) Pick(ref vote, navigation > 0f);

            if (!held) vote.ConfirmReleased = true;
            else if (vote.ConfirmReleased && pressed)
            {
                vote.Confirmed = !vote.Confirmed;
                vote.ConfirmReleased = false;
            }
        }

        private bool ReadMouseVote(ref Vote vote)
        {
            foreach (var device in vote.Input.devices)
            {
                if (device is not Mouse mouse) continue;
                if (!mouse.leftButton.wasPressedThisFrame)
                {
                    if (!mouse.leftButton.isPressed) vote.MouseReleased = true;
                    continue;
                }
                if (!vote.MouseReleased || _board.panel == null) continue;

                var position = mouse.position.ReadValue();
                position.y = Screen.height - position.y;
                var point = RuntimePanelUtils.ScreenToPanel(_board.panel, position);
                var right = _rightOption.ContainsPoint(_rightOption.WorldToLocal(point));
                if (!right && !_leftOption.ContainsPoint(_leftOption.WorldToLocal(point))) continue;
                if (vote.Confirmed && vote.Right != right) return false;

                Pick(ref vote, right);
                vote.Confirmed = !vote.Confirmed;
                vote.MouseReleased = false;
                vote.ConfirmReleased = false;
                return true;
            }
            return false;
        }

        private void Pick(ref Vote vote, bool right)
        {
            if (vote.Right == right) return;
            vote.Right = right;
            Moved?.Invoke();
        }
    }
}
