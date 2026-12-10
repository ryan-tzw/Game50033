namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;
    using UnityEngine.Events;
    using UnityEngine.InputSystem;
    using UnityEngine.UIElements;

    /// <summary>
    /// Lobby tutorial: a list of steps. Each step plays some dialogue (players locked, camera optionally
    /// focused on something), then can wait for the players to do a task before the next step.
    /// </summary>
    public sealed class LobbyTutorial : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            [Tooltip("Lines from the dialogue script for this step, in order.")]
            public string[] lineIds = Array.Empty<string>();
            [Tooltip("Optional: what the camera pans and zooms to during this step's dialogue.")]
            public Transform focusPoint;
            [Tooltip("After the dialogue, wait until CompleteTask() is called before the next step.")]
            public bool waitForTask;
            [Tooltip("What finishes this step's task automatically. None = something calls CompleteTask() (e.g. a trigger).")]
            public TutorialGoal goal;
            [Tooltip("How much: damage for Deal Damage, a count for the others.")]
            public float goalAmount = 1f;

            public string objective;
            [TextArea] public string hint;
            public TrainingZone taskZone;

            [Tooltip("Before this step's dialogue (e.g. show the thing it talks about).")]
            public UnityEvent onStepStart = new();
            [Tooltip("When the players get control for this step's task (e.g. enable its trigger).")]
            public UnityEvent onTaskStart = new();
            [Tooltip("When this step's task is completed (e.g. disable its trigger, open the next area).")]
            public UnityEvent onTaskComplete = new();

        }
        [SerializeField] private GameManager gameManager;
        [SerializeField] private TutorialDialoguePlayer dialogue;
        [SerializeField] private TutorialCombatTracker combat;
        [SerializeField] private TutorialDiscordanceHUD discordanceHUD;
        [SerializeField] private Collider houseEntrance;
        [SerializeField] private LobbyTuning tuning;
        [SerializeField] private UIDocument objectives;
        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning decorations;
        [SerializeField] private GameplayHudTuning hudTuning;
        [Header("Steps")]
        [SerializeField] private Step[] steps = Array.Empty<Step>();

        [Header("Camera")]
        [Tooltip("Empty = the main camera.")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("The script that normally moves the camera (e.g. CameraFollow); paused while focused.")]
        [SerializeField] private Behaviour cameraFollow;
        [Tooltip("Orthographic size while focused. Smaller = more zoomed in.")]
        [SerializeField, Min(0.01f)] private float zoomedSize = 3f;
        [SerializeField, Min(0f)] private float panTime = 0.8f;
        [SerializeField] private AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Afterwards")]
        [Tooltip("Runs after the last step, e.g. GameManager.StartRun.")]
        [SerializeField] private UnityEvent afterTutorial = new();


        private const int PlayerSlots = 4;
        private readonly VisualElement[] _playerRows = new VisualElement[PlayerSlots];
        private readonly CompletionStamp[] _playerStamps = new CompletionStamp[PlayerSlots];
        private readonly Player[] _displayedPlayers = new Player[PlayerSlots];
        private VisualElement _individualProgress;
        private Coroutine _routine;
        private Camera _focusedCamera;
        private Vector3 _originalCameraPosition;
        private float _originalCameraSize;
        private bool _cameraFollowWasEnabled;
        private bool _running;
        private bool _taskDone;
        private bool _gathered;
        private bool _waitingForTask;

        private TrainingZone _activeTaskZone;
        private VisualElement _objectivePanel;
        private float _previousProgress;
        private float _lastProgressAt;
        private Label _objective;
        private Label _progress;
        private CompletionStamp _sharedStamp;
        private Label _hint;
        private VisualElement _skipPrompts;
        private string _hintSource = string.Empty;
        private PromptControllers _hintControllers;

        public bool IsRunning => _running;

        private void OnEnable()
        {
            if (gameManager != null) gameManager.TutorialAccepted += Begin;
            if (combat != null) combat.GoalReached += CompleteTask;
        }

        private void OnDisable()
        {
            if (gameManager != null) gameManager.TutorialAccepted -= Begin;
            if (_running)
            {
                if (_routine != null) StopCoroutine(_routine);
                Cleanup();
            }
            if (combat != null) combat.GoalReached -= CompleteTask;
        }

        private void Begin()
        {
            if (_running || dialogue == null) return;
            if (houseEntrance) houseEntrance.enabled = true;
            BindObjectives();
            dialogue.gameObject.SetActive(true);
            _routine = StartCoroutine(Run());
        }

        /// <summary>Call from anything the players do (a trigger zone, a target being hit...) to finish the current task.</summary>
        public void CompleteTask()
        {
            if (!_waitingForTask || _taskDone) return;

            _taskDone = true;
            if (_hint != null) _hint.style.display = DisplayStyle.None;
        }

        private IEnumerator Run()
        {
            _running = true;
            var cam = targetCamera != null ? targetCamera : Camera.main;

            foreach (var step in steps)
            {
                while (gameManager.IsTutorialPromptOpen) yield return null;

                if (_objectivePanel != null) _objectivePanel.style.display = DisplayStyle.None;
                step.onStepStart.Invoke();
                while (discordanceHUD && discordanceHUD.Animating) yield return null;

                // ---- dialogue: players locked, camera optionally on the focus point
                SetPlayersLocked(true);

                var startPosition = cam.transform.position;
                var startSize = cam.orthographicSize;
                var focused = step.focusPoint != null;
                if (focused)
                {
                    _focusedCamera = cam;
                    _originalCameraPosition = startPosition;
                    _originalCameraSize = startSize;
                    _cameraFollowWasEnabled = cameraFollow && cameraFollow.enabled;
                    if (cameraFollow != null) cameraFollow.enabled = false;
                    var focusPosition = startPosition + FlatOffsetTo(cam, step.focusPoint.position);
                    yield return Move(cam, startPosition, focusPosition, startSize, zoomedSize);
                }

                dialogue.Play(step.lineIds, gameManager);
                while (dialogue && dialogue.isActiveAndEnabled && dialogue.IsPlaying) yield return null;

                if (focused)
                {
                    yield return Move(cam, cam.transform.position, startPosition, cam.orthographicSize, startSize);
                    RestoreCamera();
                }

                while (gameManager.IsTutorialPromptOpen) yield return null;
                SetPlayersLocked(false);

                // ---- task: players free, wait until CompleteTask() (a trigger, or the combat goal)
                if (!step.waitForTask) continue;
                _taskDone = false;
                _waitingForTask = true;
                ShowObjective(step);
                _previousProgress = 0f;
                _lastProgressAt = Time.time;
                _activeTaskZone = step.taskZone;
                if (_activeTaskZone && step.goal != TutorialGoal.Dodge)
                {
                    _activeTaskZone.PlayersEntered += CompleteTask;
                    _activeTaskZone.ProgressChanged += UpdateProgress;
                    UpdateProgress(_activeTaskZone.PlayersInside, _activeTaskZone.RequiredPlayers);
                }
                if (combat != null && step.goal != TutorialGoal.None)
                {
                    if (IsIndividual(step))
                    {
                        combat.PlayerProgressChanged += UpdateIndividualProgress;
                        combat.StartGoal(step.goal, step.goalAmount);
                        RefreshPlayerRows(step);
                    }
                    else
                    {
                        combat.GoalProgressChanged += UpdateProgress;
                        combat.StartGoal(step.goal, step.goalAmount);
                    }
                }

                step.onTaskStart.Invoke();
                while (!_taskDone || gameManager.IsTutorialPromptOpen)
                {
                    if (IsIndividual(step)) RefreshPlayerRows(step);
                    if (!_taskDone && _hint != null && tuning != null && tuning.tutorialHintDelay > 0f
                        && !string.IsNullOrEmpty(step.hint)
                        && Time.time - _lastProgressAt >= tuning.tutorialHintDelay)
                        _hint.style.display = DisplayStyle.Flex;
                    yield return null;
                }

                if (IsIndividual(step)) RefreshPlayerRows(step);
                yield return HoldCompletionFeedback();

                if (step.goal == TutorialGoal.Dodge && step.taskZone)
                {
                    // let the dash finish and gather in the circle
                    while (AnyDodging()) yield return null;
                    yield return Gather(step);
                }

                _waitingForTask = false;
                UnbindTaskProgress();
                if (combat != null) combat.ClearGoal();
                step.onTaskComplete.Invoke();
            }

            Cleanup();
            afterTutorial.Invoke();
        }

        private bool AnyDodging()
        {
            foreach (var player in gameManager.Players)
                if (player && player.Movement && player.Movement.IsDodging) return true;
            return false;
        }

        private IEnumerator Gather(Step step)
        {
            var zone = step.taskZone;
            ResetCompletionFeedback();
            _gathered = false;
            if (_objective != null) _objective.text = "Gather in the circle";
            if (_hint != null) _hint.style.display = DisplayStyle.None;
            zone.PlayersEntered += ArrivedAtZone;
            zone.BeginGather();
            while (!_gathered || gameManager.IsTutorialPromptOpen)
            {
                RefreshPlayerRows(step, zone);
                yield return null;
            }
            RefreshPlayerRows(step, zone);
            yield return HoldCompletionFeedback();
        }

        private void ArrivedAtZone() => _gathered = true;

        internal void SetVoteOpen(bool open) => dialogue.SetVoteOpen(open);

        internal void Skip()
        {
            if (!_running) return;
            StopCoroutine(_routine);
            Cleanup();
            afterTutorial.Invoke();
        }

        private void Cleanup()
        {
            _running = false;
            _waitingForTask = false;
            _routine = null;
            ResetCompletionFeedback();
            if (dialogue) dialogue.Stop();
            if (_activeTaskZone) _activeTaskZone.gameObject.SetActive(false);
            UnbindTaskProgress();
            if (combat)
            {
                combat.ClearGoal();
                combat.ResetDiscordance();
            }
            if (discordanceHUD) discordanceHUD.Hide();
            if (objectives) objectives.gameObject.SetActive(false);
            if (houseEntrance) houseEntrance.enabled = false;
            RestoreCamera();
            SetPlayersLocked(false);
        }

        private void RestoreCamera()
        {
            if (!_focusedCamera) return;
            _focusedCamera.transform.position = _originalCameraPosition;
            _focusedCamera.orthographicSize = _originalCameraSize;
            if (cameraFollow) cameraFollow.enabled = _cameraFollowWasEnabled;
            _focusedCamera = null;
        }

        private void BindObjectives()
        {
            if (!objectives) return;

            objectives.gameObject.SetActive(true);
            var root = objectives.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            _objectivePanel = root.Q("tutorial-objectives");
            _objective = root.Q<Label>("objective");
            _progress = root.Q<Label>("progress");
            _hint = root.Q<Label>("hint");
            _skipPrompts = root.Q("tutorial-skip-prompts");
            _hintSource = string.Empty;
            DecorateObjectives();
            RefreshHintGlyphs(InputPromptGlyphs.PresentControllers);
            _individualProgress = root.Q("individual-progress");
            _sharedStamp = CompletionStamp.Bind(_progress);
            for (var i = 0; i < _playerRows.Length; i++)
            {
                _playerRows[i] = _individualProgress.Q($"vote-p{i + 1}");
                _playerStamps[i] = CompletionStamp.Bind(_playerRows[i].Q<Label>(className: "vote-status"));
            }
            Array.Clear(_displayedPlayers, 0, _displayedPlayers.Length);
            if (theme == null) return;

            if (_objective != null) CrescendoDecorations.StyleText(_objective, theme.Subheading, theme.Cream);

            if (_progress != null) CrescendoDecorations.StyleText(_progress, theme.Label, theme.Cream);

            if (_hint != null) CrescendoDecorations.StyleText(_hint, theme.Body, theme.MutedText);

            var skipCaption = root.Q<Label>("tutorial-skip-caption");
            if (skipCaption != null)
            {
                CrescendoDecorations.StyleText(skipCaption, theme.Label, theme.Cream);
                skipCaption.style.unityTextOutlineColor = theme.BasePlum;
                skipCaption.style.unityTextOutlineWidth = 1f;
            }

            _individualProgress.Query<Label>().ForEach(label =>
                CrescendoDecorations.StyleText(label, theme.Label, theme.Cream));
        }

        private void DecorateObjectives()
        {
            var surface = _objectivePanel?.Q("tutorial-objective-surface");
            if (surface == null || surface.Q("corner-dither") != null) return;

            var gameplayHud = FindFirstObjectByType<GameplayHUD>();
            var inspection = gameplayHud ? gameplayHud.InspectionView : null;
            if (inspection == null && theme != null && decorations != null && hudTuning != null)
                inspection = new InstrumentAbilitiesView(theme, decorations, hudTuning, null);
            if (inspection == null) return;

            if (theme == null) theme = inspection.Theme;
            inspection.ApplyInspectionSurface(surface);
            var (backing, dither) = inspection.BuildInspectionDecoration(theme.Coral, 0);
            _objectivePanel.style.marginBottom = inspection.InspectionBackingClearance;
            _objectivePanel.Insert(0, backing);
            surface.Insert(0, dither);
        }

        private void LateUpdate()
        {
            if (!_running || !objectives) return;
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            _sharedStamp?.Tick();
            foreach (var stamp in _playerStamps) stamp?.Tick();
            var controllers = InputPromptGlyphs.PresentControllers;
            if (controllers != _hintControllers) RefreshHintGlyphs(controllers);
        }

        private void RefreshHintGlyphs(PromptControllers controllers)
        {
            _hintControllers = controllers;
            if (_skipPrompts != null && theme != null) InputPromptGlyphs.RefreshPausePrompts(_skipPrompts, theme, controllers);
            if (_hint != null) _hint.text = InputPromptGlyphs.ExpandInline(_hintSource, controllers);
        }

        private void ShowObjective(Step step)
        {
            ResetCompletionFeedback();
            DecorateObjectives();
            if (_objectivePanel != null) _objectivePanel.style.display = DisplayStyle.Flex;
            if (_objective != null) _objective.text = step.objective;
            if (_individualProgress != null) _individualProgress.style.display = IsIndividual(step) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_progress != null) _progress.parent.style.display = DisplayStyle.None;
            if (_hint != null)
            {
                _hintSource = step.hint ?? string.Empty;
                _hint.text = InputPromptGlyphs.ExpandInline(_hintSource, _hintControllers);
                _hint.style.display = DisplayStyle.None;
            }
        }

        private void UpdateProgress(float current, float target)
        {
            if (_taskDone) return;
            if (_progress != null && target > 0f)
            {
                _progress.parent.style.display = DisplayStyle.Flex;
                _progress.text = FormatProgress(current, target);
                _sharedStamp.SetCompleted(current >= target);
            }

            if (current > _previousProgress)
            {
                _lastProgressAt = Time.time;
                if (_hint != null) _hint.style.display = DisplayStyle.None;
            }
            _previousProgress = current;
        }

        private static bool IsIndividual(Step step) => step.goal is TutorialGoal.Dodge or TutorialGoal.DealDamage;

        private void UpdateIndividualProgress(Player player, float progress, float target)
        {
            _lastProgressAt = Time.time;
            if (_hint != null) _hint.style.display = DisplayStyle.None;
            var index = player.PlayerIndex;
            if (index >= 0 && index < PlayerSlots && _displayedPlayers[index] == player)
                SetPlayerProgress(index, progress, target, combat.CurrentGoal == TutorialGoal.Dodge ? "Dash" : null);
        }

        private void RefreshPlayerRows(Step step, TrainingZone gatherZone = null)
        {
            if (_individualProgress == null || (!gatherZone && !combat)) return;

            var present = 0;
            foreach (var player in gameManager.Players)
            {
                if (!player || player.PlayerIndex < 0 || player.PlayerIndex >= _playerRows.Length
                    || !TutorialCombatTracker.IsConnected(player.GetComponent<PlayerInput>())) continue;

                var index = player.PlayerIndex;
                var row = _playerRows[index];

                present |= 1 << index;
                row.style.display = DisplayStyle.Flex;

                if (_displayedPlayers[index] != player)
                {
                    _playerStamps[index].SetCompleted(false);
                    _displayedPlayers[index] = player;
                    TutorialPrompt.BindPlayerIcon(row, row.Q<Label>(className: "vote-number"), player);
                    row.Q<Image>(className: "tutorial-player-icon").style.unityMaterial =
                        new StyleMaterialDefinition(player.Character ? player.Character.AbilityPalette : null);
                }

                if (gatherZone) SetPlayerProgress(index, gatherZone.Contains(player.transform.position) ? 1f : 0f, 1f, "Gather");
                else SetPlayerProgress(index, combat.ProgressFor(player), combat.GoalTarget, step.goal == TutorialGoal.Dodge ? "Dash" : null);
            }
            for (var i = 0; i < _playerRows.Length; i++)
            {
                if ((present & (1 << i)) != 0) continue;
                _playerRows[i].style.display = DisplayStyle.None;
                _playerStamps[i].SetCompleted(false);
                _displayedPlayers[i] = null;
            }
        }

        private void SetPlayerProgress(int index, float progress, float target, string action)
        {
            var stamp = _playerStamps[index];
            if (stamp == null) return;
            var label = stamp.Status;
            var text = action ?? FormatProgress(progress, target);
            if (label.text != text) label.text = text;
            stamp.SetCompleted(target > 0f && progress >= target);
        }

        private static string FormatProgress(float current, float target) =>
            $"{(current >= target ? Mathf.CeilToInt(target) : Mathf.FloorToInt(current))} / {Mathf.CeilToInt(target)}";

        private void ResetCompletionFeedback()
        {
            _sharedStamp?.SetCompleted(false);
            foreach (var stamp in _playerStamps) stamp?.SetCompleted(false);
        }

        private IEnumerator HoldCompletionFeedback()
        {
            var until = _sharedStamp?.SettleAt ?? 0f;
            foreach (var stamp in _playerStamps) until = Mathf.Max(until, stamp?.SettleAt ?? 0f);
            while (Time.unscaledTime < until || gameManager.IsTutorialPromptOpen) yield return null;
        }

        private sealed class CompletionStamp : VisualElement
        {
            private const float StampSeconds = 0.3f;
            private const float ParticleSeconds = 0.45f;
            private static readonly Color Green = new Color32(146, 216, 161, 255);
            private static readonly Color PaleGreen = new Color32(206, 244, 197, 255);
            private static readonly Color Outline = new Color32(35, 32, 40, 255);
            private float _startedAt = -1f;
            private bool _animating;

            public Label Status { get; }
            public float SettleAt => _startedAt < 0f ? 0f : _startedAt + StampSeconds;

            public static CompletionStamp Bind(Label status)
            {
                if (status == null) return null;
                var parent = status.parent;
                var stamp = parent.Q<CompletionStamp>();
                if (stamp != null) return stamp;
                stamp = new CompletionStamp(status);
                parent.Add(stamp);
                return stamp;
            }

            private CompletionStamp(Label status)
            {
                Status = status;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.right = style.top = style.bottom = 0f;
                style.display = DisplayStyle.None;
                generateVisualContent += Draw;
            }

            public void SetCompleted(bool complete)
            {
                if (complete == (_startedAt >= 0f)) return;
                _startedAt = complete ? Time.unscaledTime : -1f;
                _animating = complete;
                style.display = complete ? DisplayStyle.Flex : DisplayStyle.None;
                if (complete) MarkDirtyRepaint();
                else Status.style.opacity = 1f;
            }

            public void Tick()
            {
                if (!_animating) return;
                var elapsed = Time.unscaledTime - _startedAt;
                Status.style.opacity = Mathf.Lerp(1f, 0.25f, elapsed / StampSeconds);
                _animating = elapsed < ParticleSeconds;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                var elapsed = Time.unscaledTime - _startedAt;
                var remaining = Mathf.Clamp01(elapsed / StampSeconds) - 1f;
                // Ease-out-back with a 25% peak.
                var scale = 1f + (4f * remaining + 3f) * remaining * remaining;
                var center = contentRect.center;
                var painter = context.painter2D;
                var t = Mathf.Clamp01(elapsed / ParticleSeconds);
                const int count = 8;
                for (var i = 0; i < count && t < 1f; i++)
                {
                    var angle = (i + 0.35f) * (2f * Mathf.PI / count);
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.55f);
                    var distance = Mathf.Lerp(4f, 20f + (i % 3) * 4f, t * (2f - t));
                    var point = center + direction * distance;
                    var size = (i % 2 == 0 ? 2.5f : 1.7f) * (1f - t);
                    var color = i % 2 == 0 ? Green : PaleGreen;
                    color.a = (1f - t) * 0.85f;
                    painter.fillColor = color;
                    painter.BeginPath();
                    painter.MoveTo(point + Vector2.up * size);
                    painter.LineTo(point + Vector2.right * (size * 0.7f));
                    painter.LineTo(point + Vector2.down * size);
                    painter.LineTo(point + Vector2.left * (size * 0.7f));
                    painter.ClosePath();
                    painter.Fill();
                }

                if (scale <= 0f) return;
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(-9f, 0f) * scale);
                painter.LineTo(center + new Vector2(-3f, 6f) * scale);
                painter.LineTo(center + new Vector2(10f, -7f) * scale);
                painter.lineWidth = 6f * scale;
                painter.strokeColor = Outline;
                painter.Stroke();
                painter.lineWidth = 4f * scale;
                painter.strokeColor = Green;
                painter.Stroke();
            }
        }

        private void UnbindTaskProgress()
        {
            if (combat)
            {
                combat.GoalProgressChanged -= UpdateProgress;
                combat.PlayerProgressChanged -= UpdateIndividualProgress;
            }

            if (!_activeTaskZone) return;
            _activeTaskZone.PlayersEntered -= CompleteTask;
            _activeTaskZone.PlayersEntered -= ArrivedAtZone;
            _activeTaskZone.ProgressChanged -= UpdateProgress;
            _activeTaskZone = null;
        }

        // how far to slide the camera (flat on the ground) so it looks at the target instead of where it looks now
        private static Vector3 FlatOffsetTo(Camera cam, Vector3 target)
        {
            var ground = new Plane(Vector3.up, target);
            var view = new Ray(cam.transform.position, cam.transform.forward);
            if (!ground.Raycast(view, out var distance)) return Vector3.zero;

            var offset = target - view.GetPoint(distance);
            offset.y = 0f;
            return offset;
        }

        // unscaled, so it still works if time is slowed or paused
        private IEnumerator Move(Camera cam, Vector3 fromPosition, Vector3 toPosition, float fromSize, float toSize)
        {
            for (var t = 0f; t < panTime;)
            {
                while (gameManager.IsTutorialPromptOpen) yield return null;
                var k = easing.Evaluate(t / panTime);
                cam.transform.position = Vector3.LerpUnclamped(fromPosition, toPosition, k);
                if (cam.orthographic) cam.orthographicSize = Mathf.LerpUnclamped(fromSize, toSize, k);
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            cam.transform.position = toPosition;
            if (cam.orthographic) cam.orthographicSize = toSize;
        }

        private void SetPlayersLocked(bool locked)
        {
            if (gameManager == null) return;
            foreach (var player in gameManager.Players)
                if (player != null) player.SetControlsLocked(locked);
        }

    }
}
