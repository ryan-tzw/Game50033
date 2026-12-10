namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Per-player character selection in the lobby. While selecting, the avatar is hidden and
    /// Move left/right browses the roster; Special (E / bottom face button) confirms; Defensive (Q / right face button) backs out
    /// of the lobby. Once confirmed the avatar spawns with the chosen character and can move and attack.
    /// The lobby's character-select area (UnreadyZone) can send a spawned player back to selecting via <see cref="ReturnToSelection"/>.
    ///
    /// Outside the lobby (nobody calls <see cref="BeginSelection"/>) this component does nothing,
    /// so the player prefab still works in test scenes.
    /// </summary>
    [RequireComponent(typeof(PlayerInput), typeof(Player))]
    public sealed class PlayerCharacterSelect : MonoBehaviour
    {
        public enum SelectState
        {
            NotInLobby,
            Selecting,
            Spawned,
        }

        [Tooltip("Visual root hidden while the player is still choosing a character.")]
        [SerializeField] private GameObject avatarVisual;

        [SerializeField, Range(0.1f, 1f)] private float navigateThreshold = 0.6f;

        private PlayerInput _playerInput;
        private Player _controller;
        private PlayerAbilities _abilities;
        private CharacterController _characterController;
        private InputActionAsset _boundActions;
        private InputAction _moveAction;
        private InputAction _confirmAction;
        private InputAction _backAction;

        private LobbyManager _lobby;
        private int _highlightIndex;
        private bool _navigateHeld;
        private int _selectionStartFrame;
        private bool _hasSelectionTurn;

        public SelectState State { get; private set; } = SelectState.NotInLobby;
        public PlayerInput PlayerInput => _playerInput;
        public int PlayerIndex => _playerInput.playerIndex;
        public CharacterDefinition Character { get; private set; }
        public int HighlightIndex => _highlightIndex;
        public bool IsSpawned => State == SelectState.Spawned;
        internal CharacterDefinition PreviewedCharacter => State == SelectState.Selecting && _lobby != null
            && _lobby.Roster != null && _highlightIndex >= 0 && _highlightIndex < _lobby.Roster.Count
            ? _lobby.Roster[_highlightIndex] : null;

        private void Awake() => CacheComponents();

        // PlayerInputManager raises onPlayerJoined from PlayerInput.OnEnable, i.e. during Instantiate
        // and before this component's Awake has run, so BeginSelection must be able to init us itself.
        private void CacheComponents()
        {
            if (!_playerInput)
            {
                _playerInput = GetComponent<PlayerInput>();
                _controller = GetComponent<Player>();
                _controller.Initialize();
                _abilities = GetComponent<PlayerAbilities>();
                _characterController = GetComponent<CharacterController>();
            }

            // Rebind when the keyboard demo swaps this player's runtime actions.
            if (_boundActions == _playerInput.actions)
            {
                return;
            }

            _boundActions = _playerInput.actions;
            _moveAction = _boundActions.FindAction("Player/Move", true);
            _confirmAction = _boundActions.FindAction("Player/Special", true); // E / bottom face button
            _backAction = _boundActions.FindAction("Player/Defensive", true);
        }

        public void BeginSelection(LobbyManager lobby, CharacterDefinition preferred = null)
        {
            CacheComponents();
            _lobby = lobby;
            State = SelectState.Selecting;
            _hasSelectionTurn = false;
            _selectionStartFrame = Time.frameCount;
            _navigateHeld = true; // require navigation input to return to neutral before the first step
            SetAvatarActive(false);

            var preferredIndex = -1;
            if (preferred != null)
            {
                for (var i = 0; i < _lobby.Roster.Count; i++)
                    if (_lobby.Roster[i] == preferred) preferredIndex = i;
            }
            _highlightIndex = preferredIndex >= 0 ? preferredIndex : _lobby.FirstAvailableCharacterIndex();
        }

        private void Update()
        {
            if (GameManager.IsSceneLoading || State != SelectState.Selecting || _lobby == null) return;
            if (_lobby.ActiveSelector != this)
            {
                _hasSelectionTurn = false;
                return;
            }
            if (!_hasSelectionTurn)
            {
                _hasSelectionTurn = true;
                _selectionStartFrame = Time.frameCount;
                _navigateHeld = true;
                return; // show whose turn it is before taking input
            }

            CacheComponents();

            var x = _moveAction.ReadValue<Vector2>().x;
            if (_moveAction.enabled && _playerInput.inputIsActive)
            {
                foreach (var device in _playerInput.devices)
                {
                    if (device is not Gamepad gamepad) continue;
                    var left = gamepad.dpad.left.isPressed;
                    var right = gamepad.dpad.right.isPressed;
                    if (left == right) continue;
                    x = left ? -1f : 1f;
                    break;
                }
            }
            if (!_navigateHeld && Mathf.Abs(x) >= navigateThreshold)
            {
                _navigateHeld = true;
                StepHighlight(x > 0f ? 1 : -1);
            }
            else if (Mathf.Abs(x) < navigateThreshold * 0.5f)
            {
                _navigateHeld = false;
            }

            // ignore the press that made this player join
            if (Time.frameCount == _selectionStartFrame) return;

            if (_backAction.WasPressedThisFrame())
            {
                LeaveLobby();
                return;
            }

            if (_confirmAction.WasPressedThisFrame())
            {
                TryConfirm();
            }
        }

        private void LeaveLobby()
        {
            // destroying the PlayerInput unpairs the device and makes PlayerInputManager raise
            // onPlayerLeft, which frees this slot's panel; the player can press A again to rejoin
            State = SelectState.NotInLobby;
            Destroy(gameObject);
        }

        private void StepHighlight(int direction)
        {
            var count = _lobby.Roster.Count;
            if (count == 0) return;

            var previous = _highlightIndex;
            _highlightIndex = (_highlightIndex + direction + count) % count;
            if (_highlightIndex != previous) _lobby.GetComponent<LobbyAudio>()?.PlayBrowse(_lobby.Roster[_highlightIndex]);
        }

        internal void PreviewCharacter(int rosterIndex)
        {
            if (State != SelectState.Selecting || _lobby == null || _lobby.ActiveSelector != this
                || !_hasSelectionTurn || Time.frameCount <= _selectionStartFrame || !_playerInput.inputIsActive
                || rosterIndex < 0 || rosterIndex >= _lobby.Roster.Count) return;
            if (_highlightIndex == rosterIndex) return;
            _highlightIndex = rosterIndex;
            _lobby.GetComponent<LobbyAudio>()?.PlayBrowse(_lobby.Roster[rosterIndex]);
        }

        internal void TryConfirm()
        {
            if (State != SelectState.Selecting || _lobby == null || _lobby.ActiveSelector != this
                || !_hasSelectionTurn || Time.frameCount <= _selectionStartFrame || !_playerInput.inputIsActive || _lobby.Roster.Count == 0) return;

            var character = _lobby.Roster[_highlightIndex];
            if (!_lobby.TryClaim(character, this))
            {
                _lobby.GetComponent<LobbyAudio>()?.PlayInvalid();
                return; // someone else already has it
            }

            var lobby = _lobby;
            if (character.PlayerPrefab != null)
            {
                if (!lobby.TrySpawnSelectedCharacter(this, character))
                {
                    lobby.Release(this);
                    lobby.GetComponent<LobbyAudio>()?.PlayInvalid();
                }
                else lobby.GetComponent<LobbyAudio>()?.PlayConfirm();

                return;
            }

            // the character controller is disabled while selecting, so the move is not blocked.
            transform.position = lobby.GetSpawnPosition(PlayerIndex, transform.position);
            CompleteSelection(lobby, character);
            lobby.GetComponent<LobbyAudio>()?.PlayConfirm();
        }

        internal void CompleteSelection(LobbyManager lobby, CharacterDefinition character)
        {
            CacheComponents();
            _lobby = lobby;
            Character = character;
            State = SelectState.Spawned;

            _controller.ApplyCharacter(character);
            SetAvatarActive(true);
            GetComponent<PlayerLocator>()?.LocateForSelection();
        }

        /// <summary>
        /// Back to character select: hide the avatar and browse again, starting on the character this player
        /// had. The claim is kept until they confirm, so nobody else can take it while they decide and they can
        /// still keep it, confirming another character releases it. Only valid for a spawned player in the lobby.
        /// </summary>
        internal void ReturnToSelection()
        {
            if (State != SelectState.Spawned || _lobby == null || _lobby.SelectionLocked) return;

            var lobby = _lobby;
            var previous = Character;
            Character = null;
            BeginSelection(lobby, previous);
            lobby.GetComponent<LobbyAudio>()?.PlayBack();
        }

        internal void DetachFromLobby()
        {
            _lobby = null;
            State = SelectState.NotInLobby;
        }

        private void SetAvatarActive(bool active)
        {
            if (avatarVisual) avatarVisual.SetActive(active);
            _characterController.enabled = active;
            _controller.enabled = active;
            if (_abilities) _abilities.enabled = active;
        }

    }
}
