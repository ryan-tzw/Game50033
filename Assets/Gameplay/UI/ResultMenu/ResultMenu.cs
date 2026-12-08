namespace Game50033
{
    using System.Linq;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UIElements;
    using LegacyImage = UnityEngine.UI.Image;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultMenu : MonoBehaviour
    {
        [SerializeField] private EncounterManager encounterManager;
        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning decorations;
        [SerializeField] private Font musicFont;
        private const int SeatedPoseIndex = 1;

        [SerializeField] private Sprite[] playerImage;
        [SerializeField] private GameObject[] playerPrefab;

        private Label _continueText;
        private VisualElement _defeatButtons;
        private GameManager _gameManager;
        private readonly Dictionary<int, List<ResultAwardBadge>> _modalAwards = new();
        private VisualElement _retryChoice, _lobbyChoice, _choiceNote;
        private Label _readyCount;
        private bool _victory;
        private VisualElement _runStaffRow;
        private VisualElement _runTotalTime;
        private readonly System.Collections.Generic.List<Image> _victoryPlayerImages = new();
        private float _victoryPoseStartedAt;
        private string _grade;
        private VisualElement _results;
        private VisualElement _banner;
        private VisualElement _victoryPrompt;
        private Label _victoryStatus;
        private VictoryReadyZone _victoryZone;
        private GameplayHUD _awardHud;
        private Camera _camera;
        private int _bannerRevision = -1;

        private void OnEnable()
        {
            if (!TryGetComponent<UIDocument>(out var document) || encounterManager == null || theme == null || decorations == null)
                return;

            _gameManager = encounterManager.FlowManager;
            if (_gameManager != null) _gameManager.FullSetSummaryOpened += ShowCompletedRun;
            _awardHud = FindFirstObjectByType<GameplayHUD>();
            if (_gameManager != null && _awardHud != null) _gameManager.ToggleResultInspection = _awardHud.ToggleInspection;
            if (_gameManager != null && _gameManager.ShowFullSetSummary)
            {
                ShowRunSummary(document.rootVisualElement, _gameManager.Flow, _gameManager.RunResults,
                    encounterManager.BattleOutcome == "VICTORY");
                return;
            }
            BindView(document.rootVisualElement, encounterManager.TeamScore, encounterManager.ResultBossName);
            if (_results == null) return;
            if (_victory)
            {
                _victoryZone = FindFirstObjectByType<VictoryReadyZone>();
                if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(true);
            }

            if (_awardHud != null)
            {
                _awardHud.EnableResultsLayout();
                if (_victory)
                    _awardHud.ShowResultAwards(encounterManager);
            }
            if (!_victory)
            {
                ShowDefeatPlayers(_results.Q("defeat-players"));
                if (_gameManager != null && _gameManager.CanChooseDefeatAction) BuildDefeatChoices();
            }
        }

        private void ShowCompletedRun()
        {
            if (_results == null || !TryGetComponent<UIDocument>(out var document)) return;
            if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(false);
            _victoryZone = null;
            _victoryPrompt.style.display = DisplayStyle.None;
            _awardHud?.ClearResultAwards();
            _results.UnregisterCallback<GeometryChangedEvent>(ResizeBanner);
            _results.RemoveFromClassList("results--victory");
            _banner = null;
            ShowRunSummary(document.rootVisualElement, _gameManager.Flow, _gameManager.RunResults, victory: true);
            SetDefeatReadyCount(_gameManager.ReadyCount, _gameManager.PlayerCount);
        }

        private void BindView(VisualElement root, EncounterScore score, string bossName)
        {
            root.pickingMode = PickingMode.Ignore;
            var results = root.Q("results");
            if (results == null) return;

            _results = results;
            _banner = results.Q("victory-banner");
            _victory = score.Victory;
            _grade = score.Grade;
            results.EnableInClassList("results--victory", _victory);
            results.EnableInClassList("results--defeat", !_victory);

            if (_victory) ShowVictory(results);
            else ShowDefeat(results);

            SetDuration(_banner.Q<Label>("victory-time"), score);
            _banner.Q("victory-boss-name")?.RemoveFromHierarchy();
            _banner.Q("score-meters")?.RemoveFromHierarchy();
            if (_victory)
            {
                if (!string.IsNullOrEmpty(bossName))
                {
                    var boss = RunLabel(bossName, theme.Heading, 24f);
                    boss.name = "victory-boss-name";
                    boss.AddToClassList("victory-boss-name");
                    boss.style.unityTextOutlineColor = theme.BasePlum;
                    boss.style.unityTextOutlineWidth = 1.5f;
                    _banner.Insert(_banner.IndexOf(_banner.Q("victory-duration")), boss);
                }
                _banner.Add(BuildScoreMeters(score, compact: false));
            }
            RefreshBanner();
            var transitions = decorations.transitions;
            if (transitions == null) return;
            if (_victory)
                new CrescendoPanelTransition(_banner, transitions, theme.Coral).SetVisible(true, transitions.resultDuration);
            else
            {
                var frame = results.Q("result-frame");
                new CrescendoPanelTransition(frame, transitions, DefeatAccent).SetVisible(true, transitions.resultDuration);
            }
        }

        internal void ShowPreview(VisualElement root, CrescendoUiTheme uiTheme, CrescendoUiPlaygroundTuning uiTuning,
            Font notationFont, Sprite seatedPose, GameObject[] instruments, CharacterDefinition[] roster, bool victory)
        {
            theme = uiTheme;
            decorations = uiTuning;
            musicFont = notationFont;
            playerImage = new[] { (Sprite)null, seatedPose };
            playerPrefab = instruments;
            int team = roster.Count(character => character != null);
            BindView(root, new EncounterScore(victory, 130f, 120, team, 1, 1,
                victory ? team * 5 / 2 : 0, team * 5), "Black Bolt");
            if (victory)
            {
                SetContinueText("Everyone stand in the glowing circle to continue.");
                _victoryStatus.text = "2/4 ready";
                _victoryPrompt.style.left = new Length(66f, LengthUnit.Percent);
                _victoryPrompt.style.top = new Length(64f, LengthUnit.Percent);
                _victoryPrompt.style.visibility = Visibility.Visible;
                return;
            }

            var players = _results.Q("defeat-players");
            for (var i = 0; i < roster.Length; i++)
            {
                var character = roster[i];
                if (character == null) continue;
                AddDefeatPlayer(players, character, character.Tint, i);
            }
            BuildDefeatChoices();
            SetDefeatReadyCount(2, roster.Length);
        }

        internal void ShowFullSetPreview(VisualElement root, CrescendoUiTheme uiTheme, CrescendoUiPlaygroundTuning uiTuning,
            Font notationFont, Sprite seatedPose, GameObject[] instruments, CharacterDefinition[] roster, GameFlow flow, bool victory)
        {
            theme = uiTheme;
            decorations = uiTuning;
            musicFont = notationFont;
            playerImage = new[] { (Sprite)null, seatedPose };
            playerPrefab = instruments;

            var results = new Dictionary<int, RunEncounterResult>();
            var count = victory ? flow.runScenes.Length : Mathf.Min(2, flow.runScenes.Length);
            for (var index = 0; index < count; index++)
            {
                var won = victory || index < count - 1;
                var players = new List<RunPlayerResult>();
                for (var slot = 0; slot < roster.Length; slot++)
                    if (roster[slot] != null)
                        players.Add(new RunPlayerResult(slot, roster[slot], won ? SampleAward(slot + index) : null));
                int target = index switch { 0 => 120, 1 => 180, _ => 300 };
                var score = new EncounterScore(won, 130f + index * 44f, target, players.Count,
                    index == 0 ? 1 : 0, index == 0 ? 1 : 0, won ? players.Count * (index == 0 ? 3 : 5) : 0,
                    players.Count * 5);
                results.Add(index, new RunEncounterResult(index, flow.FullSetBossName(index), score, players));
            }
            ShowRunSummary(root, flow, results, victory);
            SetDefeatReadyCount(2, roster.Count(character => character != null));
        }

        internal static EncounterAward SampleAward(int index) => (EncounterAward)(index % 11);

        private Color DefeatAccent => Color.Lerp(theme.Coral, theme.MutedText, 0.35f);

        private void ShowDefeat(VisualElement results)
        {
            DecorateModal(results, DefeatAccent);
            var content = results.Q("result-content");
            content.Insert(0, _banner);
        }

        private void DecorateModal(VisualElement results, Color accent, bool allowArtOverflow = false)
        {
            var frame = results.Q("result-frame");
            var content = results.Q("result-content");
            frame.Insert(0, CrescendoDecorations.Backing(decorations.panel, decorations.backing,
                decorations.backingMaterial, accent, edgeScale: 0.65f,
                motionScale: _victory ? 1f : decorations.defeatMotionScale));
            var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
            surface.AddToClassList("result-surface");
            surface.pickingMode = PickingMode.Ignore;
            var cornerInk = CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial, accent,
                0.34f, animate: false);
            if (allowArtOverflow)
            {
                surface.style.overflow = Overflow.Visible;
                var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                clip.AddToClassList("result-corner-clip");
                var radius = decorations.panel.radius;
                clip.style.borderTopLeftRadius = clip.style.borderTopRightRadius =
                    clip.style.borderBottomLeftRadius = clip.style.borderBottomRightRadius = radius;
                clip.Add(cornerInk);
                surface.Add(clip);
            }
            else surface.Add(cornerInk);
            frame.Add(surface);
            surface.Add(content);

            var prompt = content.Q("result-continue");
            var highlight = CrescendoDecorations.Strip(new Label { pickingMode = PickingMode.Ignore },
                decorations.highlight, CrescendoDecorations.Alpha(Color.Lerp(theme.SecondarySurface, accent, 0.24f), 0.95f));
            highlight.AddToClassList("result-continue-highlight");
            prompt.Insert(0, highlight);
            _defeatButtons = prompt.Q("defeat-buttons");
            InputPromptGlyphs.RefreshAlternatives(_defeatButtons, "E", "A", theme);
            _continueText = content.Q<Label>("continue");
            CrescendoDecorations.StyleText(_continueText, theme.Label, theme.Cream);
            content.Q("continue-icon").style.unityBackgroundImageTintColor = theme.Cream;
        }

        private void BuildDefeatChoices()
        {
            var choices = _results.Q("defeat-actions");
            choices.style.display = DisplayStyle.Flex;
            // The result action is shared. UI Toolkit mouse clicks select it, and paired players cast their own votes.
            _retryChoice = AddChoice(choices, "Retry Encounter", DefeatAction.RetryEncounter);
            _lobbyChoice = AddChoice(choices, "Back to Lobby", DefeatAction.BackToLobby);
            _choiceNote = CrescendoDecorations.FloatingNote(17f, theme.Cream, theme.Coral);
            _choiceNote.AddToClassList("result-choice-note");
            var prompt = _results.Q("result-continue");
            prompt.Q("continue-icon").style.display = DisplayStyle.None;
            prompt.Insert(1, InputPromptGlyphs.Navigation(theme, true, "Choose"));
        }

        private Button AddChoice(VisualElement parent, string title, DefeatAction action)
        {
            var button = new Button(() =>
            {
                if (_gameManager != null) _gameManager.SelectDefeatAction(action);
                else ShowDefeatChoice(action);
            }) { focusable = false };
            button.AddToClassList("crescendo-menu-button");
            button.style.paddingLeft = 29;
            var highlight = CrescendoDecorations.Strip(new Label { pickingMode = PickingMode.Ignore },
                decorations.highlight, CrescendoDecorations.Alpha(theme.Coral, 0.48f));
            highlight.AddToClassList("crescendo-menu-highlight");
            button.Add(highlight);
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            CrescendoDecorations.StyleText(label, theme.Label, theme.Cream);
            button.Add(label);
            parent.Add(button);
            return button;
        }

        private void ShowRunSummary(VisualElement root, GameFlow flow, IReadOnlyDictionary<int, RunEncounterResult> records, bool victory)
        {
            root.pickingMode = PickingMode.Ignore;
            _results = root.Q("results");
            if (_results == null) return;
            _victory = victory;
            var accent = _victory ? theme.Coral : DefeatAccent;
            _results.AddToClassList("results--run-summary");
            _results.Q("victory-banner").style.display = DisplayStyle.None;
            _results.Q("defeat-players").style.display = DisplayStyle.None;
            DecorateModal(_results, accent, allowArtOverflow: true);

            var summary = new VisualElement { name = "full-set-summary", pickingMode = PickingMode.Ignore };
            summary.AddToClassList("run-summary");
            _results.Q("result-content").Insert(0, summary);
            _runStaffRow = AddGroup(summary, "run-summary-heading");
            RefreshRunStaff();

            var encounters = RunRow(summary);
            var total = 0f;
            for (var index = 0; index < flow.runScenes.Length; index++)
            {
                records.TryGetValue(index, out var result);
                var column = RunColumn(encounters);
                column.name = $"run-encounter-{index + 1}";
                if (result != null) total += result.Duration;
                else column.style.opacity = 0.58f;
                var bossName = RunLabel(result?.BossName ?? flow.FullSetBossName(index), theme.Heading, 28f);
                bossName.AddToClassList("run-summary-boss-name");

                var grade = new VisualElement { pickingMode = PickingMode.Ignore };
                grade.AddToClassList("run-summary-grade");
                var tune = decorations.victoryBanner;
                var gradeHeight = tune.gradeSize + 24f;
                grade.style.height = gradeHeight;
                var gradeCenter = new Vector2(122f, gradeHeight * 0.5f);
                var backingSlot = index + 1;
                if (result != null) AddGradeSplotch(grade, gradeCenter, accent, backingSlot);
                else AddVictoryInk(grade, gradeCenter, new Vector2(134f, 74f), tune.splotch,
                    tune.splotchRadius, accent, tune.edgeDitherWidth, backingSlot);
                grade.Add(RunLettering(result?.Grade ?? "Not reached", result != null ? tune.gradeSize : 21f));
                column.Add(grade);
                column.Insert(0, bossName);
                string durationText = result == null ? "—" : FormatDuration(result.Duration);
                var time = RunLabel(durationText, theme.Numbers, tune.durationSize);
                if (result == null) column.Add(time);
                else
                {
                    var timeInk = AddGroup(column, "run-summary-battle-time");
                    timeInk.Add(CrescendoDecorations.BrushStroke(tune.durationInk, decorations.backingMaterial, theme.Cream));
                    time.style.color = theme.BasePlum;
                    timeInk.Add(time);
                    if (result.Victory) column.Add(BuildScoreMeters(result.Score, compact: true));
                }
            }

            var duration = new VisualElement { name = "run-total-duration", pickingMode = PickingMode.Ignore };
            duration.AddToClassList("run-summary-total");
            duration.Add(RunLabel("Total battle duration", theme.Label, 22f));
            var totalTime = AddGroup(duration, "run-summary-total-time");
            _runTotalTime = totalTime;
            totalTime.userData = flow.runScenes.Length + 1;
            RefreshRunDurationInk();
            totalTime.Add(RunLettering(FormatDuration(total), 54f));
            summary.Add(duration);
            _victoryPoseStartedAt = Time.unscaledTime;
            BuildRunAwards(summary, records.Values.OrderBy(result => result.Index).ToArray());

            _continueText.text = "Return to Lobby";
            _readyCount = RunLabel(string.Empty, theme.Label, 18f);
            _readyCount.name = "run-ready-count";
            _results.Q("result-content").Add(_readyCount);
            var transitions = decorations.transitions;
            if (transitions != null)
                new CrescendoPanelTransition(_results.Q("result-frame"), transitions, accent).SetVisible(true, transitions.resultDuration);
        }

        private void RefreshRunStaff()
        {
            _bannerRevision = decorations.Revision;
            _runStaffRow.Clear();
            var staff = CrescendoDecorations.Staff(decorations.fullSetStaff, musicFont, theme.Cream,
                700f, 58f, theme.Coral, theme.BasePlum, 2.8f, theme.Coral);
            staff.name = "run-summary-staff";
            staff.style.left = Length.Percent(50f);
            staff.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0);
            _runStaffRow.Add(staff);
            _runStaffRow.Add(RunLettering(_victory ? "Full Set Complete!" : "Full Set Ended", 56f, coralOverprint: _victory));
        }

        private void RefreshRunDurationInk()
        {
            _runTotalTime.Q("run-summary-duration-ink")?.RemoveFromHierarchy();
            _runTotalTime.style.marginTop = decorations.fullSetTotalLabelGap;
            var center = new Vector2(90f, 28f) + decorations.fullSetTotalBackingOffset;
            var ink = AddVictoryInk(_runTotalTime, center, decorations.fullSetTotalBackingSize,
                decorations.victoryBanner.durationInk, 22f, _victory ? theme.Coral : DefeatAccent, 0f,
                (int)_runTotalTime.userData);
            ink.name = "run-summary-duration-ink";
            _runTotalTime.Insert(0, ink);
        }

        private void BuildRunAwards(VisualElement summary, RunEncounterResult[] records)
        {
            var players = AddGroup(summary, "result-player-row");
            players.name = "run-players";
            foreach (var group in records.SelectMany(result => result.Players.Select(player => (result.Index, Player: player)))
                         .GroupBy(entry => (entry.Player.Slot, entry.Player.Character)).OrderBy(group => group.Key.Slot))
            {
                var column = AddGroup(players, "result-player");
                column.name = $"run-player-{group.Key.Slot}";
                var character = group.Key.Character;
                var tint = character != null ? character.Tint : theme.Cream;
                column.Add(BuildPlayerArt(character, tint, celebrate: _victory));
                foreach (var entry in group)
                {
                    if (entry.Player.Award is not { } award) continue;
                    AddModalAward(column, group.Key.Slot, ResultAwardBadge.Create(tint, award, theme,
                        decorations, group.Key.Slot, encounterNumber: entry.Index + 1));
                }
            }
        }

        private VisualElement RunLettering(string text, float size, bool coralOverprint = false)
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList("run-summary-lettering");
            var tune = decorations.victoryBanner;
            var offset = coralOverprint ? tune.victoryHeadingOverprintOffset : tune.overprintOffset;
            var outline = coralOverprint ? tune.victoryHeadingOutline : tune.titleOutline;
            if (coralOverprint) AddInkLayer(theme.BasePlum, Vector2.zero, outline);
            AddInkLayer(theme.BasePlum, offset, outline);
            if (coralOverprint) AddInkLayer(theme.Coral, offset, 0f);
            group.Add(RunLabel(text, theme.Heading, size));
            return group;

            void AddInkLayer(Color tint, Vector2 position, float outlineWidth)
            {
                var ink = RunLabel(text, theme.Heading, size);
                ink.style.position = Position.Absolute;
                ink.style.top = ink.style.bottom = ink.style.left = ink.style.right = 0;
                StyleInkLayer(ink, text, size, tint, position, outlineWidth);
                group.Add(ink);
            }
        }

        private Label RunLabel(string text, CrescendoUiTheme.Typography typography, float size)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            CrescendoDecorations.StyleText(label, typography, theme.Cream);
            label.style.fontSize = size;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            return label;
        }

        private static VisualElement RunRow(VisualElement parent) => AddGroup(parent, "run-summary-row");
        private static VisualElement RunColumn(VisualElement parent) => AddGroup(parent, "run-summary-column");

        private static VisualElement AddGroup(VisualElement parent, string className)
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList(className);
            parent.Add(group);
            return group;
        }

        private void ShowDefeatPlayers(VisualElement row)
        {
            if (_gameManager == null) return;
            foreach (var player in _gameManager.Players.Where(player => player != null).OrderBy(player => player.PlayerIndex))
                AddDefeatPlayer(row, player.Character, player.CharacterTint, player.PlayerIndex);
        }

        private void AddDefeatPlayer(VisualElement row, CharacterDefinition character, Color accent, int slot)
        {
            var entry = AddGroup(row, "result-player");
            entry.name = $"defeat-player-{slot}";
            entry.Add(BuildPlayerArt(character, accent));
        }

        private void AddModalAward(VisualElement column, int slot, ResultAwardBadge badge)
        {
            if (!_modalAwards.TryGetValue(slot, out var awards)) _modalAwards.Add(slot, awards = new());
            awards.Add(badge);
            column.Add(badge);
        }

        private VisualElement BuildPlayerArt(CharacterDefinition character, Color tint, bool celebrate = false)
        {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("defeat-award-art");
            var seatedPose = playerImage != null && playerImage.Length > SeatedPoseIndex ? playerImage[SeatedPoseIndex] : null;
            var victoryFrames = decorations.victoryPlayerFrames;
            var animate = celebrate && victoryFrames != null && victoryFrames.Length > 0;
            var body = animate ? victoryFrames[0] : celebrate ? character?.Sprite : seatedPose ?? character?.Sprite;
            var bodyImage = SpriteImage(body, tint, "defeat-player-sprite");
            art.Add(bodyImage);
            if (animate) _victoryPlayerImages.Add(bodyImage);

            // The original results prefabs are serialized in instrument order.
            var index = character?.DisplayName switch { "Cymbals" => 0, "Guitar" => 1, "Flute" => 2, "Trombone" => 3, _ => -1 };
            if (index < 0 || playerPrefab == null || index >= playerPrefab.Length || playerPrefab[index] == null) return art;

            var images = playerPrefab[index].GetComponentsInChildren<LegacyImage>(true);
            if (images.Length > 1)
                art.Add(SpriteImage(images[1].sprite, images[1].color, "defeat-instrument-sprite"));
            return art;
        }

        private static Image SpriteImage(Sprite sprite, Color tint, string className)
        {
            var image = new Image { sprite = sprite, tintColor = tint, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList(className);
            return image;
        }

        private void OnDisable()
        {
            if (_gameManager != null) _gameManager.FullSetSummaryOpened -= ShowCompletedRun;
            if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(false);
            if (_awardHud != null) _awardHud.ClearResultAwards();
            _results?.UnregisterCallback<GeometryChangedEvent>(ResizeBanner);
            _results = _banner = _victoryPrompt = null;
            _continueText = _victoryStatus = null;
            _readyCount = null;
            _runStaffRow = null;
            _runTotalTime = null;
            _victoryPlayerImages.Clear();
            _modalAwards.Clear();
            _defeatButtons = null;
            _retryChoice = _lobbyChoice = _choiceNote = null;
            _gameManager = null;
            _victoryZone = null;
            _awardHud = null;
            _camera = null;
            _victory = false;
            _bannerRevision = -1;
        }

        private void LateUpdate() => UpdatePreview();

        internal void UpdatePreview()
        {
            if (_results == null) return;
            InputPromptGlyphs.RefreshAlternatives(_defeatButtons, "E", "A", theme);
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            if (_victoryPlayerImages.Count > 0 && decorations.victoryPlayerFrames is { Length: > 0 } frames)
            {
                var index = (int)((Time.unscaledTime - _victoryPoseStartedAt) * decorations.victoryPlayerFramesPerSecond);
                var sprite = frames[index % frames.Length];
                foreach (var image in _victoryPlayerImages)
                    if (image.sprite != sprite) image.sprite = sprite;
            }
            if (_choiceNote != null)
                _choiceNote.style.translate = new Translate(0f, Mathf.Sin(Time.unscaledTime * 6f) * 2f);
            if (_gameManager != null && _gameManager.UsesResultReadyUp)
                foreach (var player in _gameManager.Players)
                {
                    if (player == null || !_modalAwards.TryGetValue(player.PlayerIndex, out var awards)) continue;
                    var step = _gameManager.InspectedAwardStep(player);
                    var index = step.HasValue ? (step.Value % awards.Count + awards.Count) % awards.Count : -1;
                    for (var i = 0; i < awards.Count; i++) awards[i].Inspect(i == index);
                }
            if (_bannerRevision != decorations.Revision)
            {
                _results.Query(name: "score-meters").ForEach(ApplyScoreMeterSpacing);
                if (_banner != null) RefreshBanner();
                if (_runStaffRow != null)
                {
                    RefreshRunStaff();
                    RefreshRunDurationInk();
                }
            }
            if (_victoryZone != null) UpdateVictoryPrompt();
        }

        internal void SetContinueText(string text)
        {
            if (_continueText != null) _continueText.text = text;
        }

        internal void SetDefeatReadyCount(int ready, int total)
        {
            var count = $"{ready}/{total} ready";
            if (_readyCount != null) _readyCount.text = count;
            else if (_retryChoice != null)
            {
                ShowDefeatChoice(_gameManager != null ? _gameManager.SelectedDefeatAction : DefeatAction.RetryEncounter);
                SetContinueText($"Confirm  ({count})");
            }
            else SetContinueText($"Return to the lobby  ({count})");
        }

        private void ShowDefeatChoice(DefeatAction action)
        {
            var retry = action == DefeatAction.RetryEncounter;
            _retryChoice.EnableInClassList("is-selected", retry);
            _lobbyChoice.EnableInClassList("is-selected", !retry);
            var selected = retry ? _retryChoice : _lobbyChoice;
            if (_choiceNote.parent != selected) selected.Add(_choiceNote);
        }

        private void ShowVictory(VisualElement results)
        {
            _victoryPrompt = results.Q("victory-prompt");
            _victoryStatus = results.Q<Label>("victory-status");
            _continueText = results.Q<Label>("victory-continue");
            _victoryPrompt.style.backgroundColor = CrescendoDecorations.Alpha(theme.BasePlum, 0.94f);
            _victoryPrompt.style.borderTopColor = _victoryPrompt.style.borderRightColor =
                _victoryPrompt.style.borderBottomColor = _victoryPrompt.style.borderLeftColor =
                    CrescendoDecorations.Alpha(theme.Coral, 0.82f);
            CrescendoDecorations.StyleText(_continueText, theme.Body, theme.Cream);
            CrescendoDecorations.StyleText(_victoryStatus, theme.Label, theme.Coral);

        }

        private void RefreshBanner()
        {
            _bannerRevision = decorations.Revision;
            var tune = decorations.victoryBanner;
            if (_victory) _banner.style.top = tune.top;
            ScaleBanner(_results.contentRect.width);
            _results.UnregisterCallback<GeometryChangedEvent>(ResizeBanner);
            _results.RegisterCallback<GeometryChangedEvent>(ResizeBanner);

            var art = _banner.Q("victory-decoration");
            art.Clear();
            var staff = CrescendoDecorations.Staff(tune.staff, musicFont, theme.Cream,
                tune.staffWidth, 68f, theme.BasePlum, theme.BasePlum, 2.8f, theme.BasePlum);
            if (!_victory) staff.style.opacity = tune.staff.opacity * 0.72f;
            art.Add(staff);
            AddGradeSplotch(art, new Vector2(264f, 143f), _victory ? theme.Coral : DefeatAccent);

            StyleOutcomeInk("victory-title", _victory ? "Victory" : "Defeat", tune.titleSize,
                _victory ? tune.victoryHeadingOutline : tune.titleOutline,
                _victory ? theme.Coral : theme.BasePlum,
                _victory ? tune.victoryHeadingOverprintOffset : tune.overprintOffset);
            StyleOutcomeInk("victory-grade", _grade, tune.gradeSize, tune.gradeOutline);
            var duration = _banner.Q("victory-duration");
            duration.Q("victory-duration-ink")?.RemoveFromHierarchy();
            var ink = CrescendoDecorations.BrushStroke(tune.durationInk, decorations.backingMaterial,
                _victory ? theme.BasePlum : theme.Cream);
            ink.name = "victory-duration-ink";
            duration.Insert(0, ink);
            duration.Q<Label>("victory-time").style.fontSize = tune.durationSize;
        }

        private void ResizeBanner(GeometryChangedEvent evt) => ScaleBanner(evt.newRect.width);

        private void ScaleBanner(float viewportWidth)
        {
            var tune = decorations.victoryBanner;
            var width = _banner.resolvedStyle.width;
            var availableWidth = _victory ? viewportWidth * 0.96f : viewportWidth * 0.94f - 48f;
            var preferredScale = _victory ? tune.scale : Mathf.Min(1f, tune.scale);
            var scale = availableWidth > 0f && width > 0f
                ? Mathf.Min(preferredScale, availableWidth / width)
                : preferredScale;
            _banner.style.scale = new Scale(Vector2.one * scale);
        }

        private void AddGradeSplotch(VisualElement target, Vector2 gradeCenter, Color accent, int backingSlot = 0)
        {
            var tune = decorations.victoryBanner;
            AddVictoryInk(target, gradeCenter + tune.splotchOffset, tune.splotchSize,
                tune.splotch, tune.splotchRadius, accent, tune.edgeDitherWidth, backingSlot);
        }

        private VisualElement AddVictoryInk(VisualElement target, Vector2 center, Vector2 size,
            CrescendoDecorations.BackingStyle style, float radius, Color color, float edgeDitherWidth, int backingSlot = 0)
        {
            var patch = new VisualElement { pickingMode = PickingMode.Ignore };
            patch.style.position = Position.Absolute;
            patch.style.left = center.x - size.x * 0.5f;
            patch.style.top = center.y - size.y * 0.5f;
            patch.style.width = size.x;
            patch.style.height = size.y;
            patch.Add(CrescendoDecorations.Backing(decorations.panel, style, decorations.backingMaterial,
                color, playerSlot: backingSlot, cornerRadius: radius, fillInterior: true, edgeDitherWidth: edgeDitherWidth));
            target.Add(patch);
            return patch;
        }

        private void StyleOutcomeInk(string name, string text, float size, float outline, Color? overprint = null,
            Vector2? overprintOffset = null)
        {
            var offset = overprintOffset ?? decorations.victoryBanner.overprintOffset;
            SetLayer("-cream-silhouette", theme.BasePlum, Vector2.zero, outline);
            SetLayer("-ink-silhouette", theme.BasePlum, offset, outline);
            SetLayer("-ink", overprint ?? theme.BasePlum, offset, 0f);
            SetLayer(string.Empty, theme.Cream, Vector2.zero, 0f);

            void SetLayer(string suffix, Color tint, Vector2 position, float outlineWidth)
                => StyleInkLayer(_banner.Q<Label>(name + suffix), text, size, tint, position, outlineWidth);
        }

        private void StyleInkLayer(Label layer, string text, float size, Color tint, Vector2 position, float outlineWidth)
        {
            layer.text = text;
            CrescendoDecorations.StyleText(layer, theme.Heading, tint);
            layer.style.fontSize = size;
            layer.style.translate = new Translate(position.x, position.y);
            layer.style.unityTextOutlineColor = theme.BasePlum;
            layer.style.unityTextOutlineWidth = outlineWidth;
        }

        private VisualElement BuildScoreMeters(EncounterScore score, bool compact)
        {
            var meters = new VisualElement { name = "score-meters", pickingMode = PickingMode.Ignore };
            meters.AddToClassList("result-score-meters");
            meters.EnableInClassList("result-score-meters--compact", compact);
            AddMeter("time", score.TimePoints / EncounterScore.MaxTimePoints, new Color32(231, 185, 101, 255),
                "Time: Clear within the target time for full points.");
            AddMeter("knockdowns", score.KnockdownPoints / EncounterScore.MaxKnockdownPoints, new Color32(163, 184, 215, 255),
                "Knockdowns: Fewer team knockdowns earn more points.");
            AddMeter("health", score.HealthPoints / EncounterScore.MaxHealthPoints, theme.Coral,
                "Health: More team health remaining earns more points.");
            ApplyScoreMeterSpacing(meters);
            return meters;

            void AddMeter(string metric, double fraction, Color accent, string explanation)
            {
                var row = new VisualElement { name = "score-" + metric };
                row.AddToClassList("result-score-meter");
                var brush = decorations.victoryBanner.durationInk;
                var overprint = CrescendoDecorations.BrushStroke(brush, decorations.backingMaterial, accent);
                overprint.style.translate = new Translate(2f, 2f);
                row.Add(overprint);
                row.Add(CrescendoDecorations.BrushStroke(brush, decorations.backingMaterial, theme.BasePlum, accent, 1f));

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("result-score-icon");
                icon.AddToClassList("result-score-icon--" + metric);
                icon.style.unityBackgroundImageTintColor = accent;
                row.Add(icon);

                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("result-score-track");
                var slant = compact ? 4f : 5f;
                CrescendoDecorations.PaintRibbon(track, theme.BasePlum, theme.Cream, 1f, slant);
                var well = new VisualElement { pickingMode = PickingMode.Ignore };
                well.AddToClassList("result-score-well");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList("result-score-fill");
                fill.style.width = Length.Percent(Mathf.Clamp01((float)fraction) * 100f);
                CrescendoDecorations.PaintRibbon(fill, accent, Color.clear, 0f, slant);
                well.Add(fill);
                track.Add(well);
                row.Add(track);

                var tooltip = new VisualElement { name = "score-meter-tooltip", pickingMode = PickingMode.Ignore };
                tooltip.AddToClassList("result-award-tooltip");
                var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
                surface.pickingMode = PickingMode.Ignore;
                var description = new Label(explanation) { pickingMode = PickingMode.Ignore };
                CrescendoDecorations.StyleText(description, theme.Body, theme.Cream);
                surface.Add(description);
                tooltip.Add(surface);
                row.RegisterCallback<PointerEnterEvent>(_ => row.Add(tooltip));
                row.RegisterCallback<PointerLeaveEvent>(_ => tooltip.RemoveFromHierarchy());

                meters.Add(row);
            }
        }

        private void ApplyScoreMeterSpacing(VisualElement meters)
        {
            var spacing = meters.ClassListContains("result-score-meters--compact")
                ? decorations.fullSetScoreMeters : decorations.victoryScoreMeters;
            meters.style.marginTop = spacing.durationGap;
            foreach (var row in meters.Children())
            {
                row.style.marginBottom = spacing.rowGap;
                row.Q(className: "result-score-icon").style.marginRight = spacing.iconGap;
            }
        }

        private void SetDuration(Label label, EncounterScore score)
        {
            label.text = $"Battle duration  {FormatDuration(score.Duration)}";
            CrescendoDecorations.StyleText(label, theme.Numbers, _victory ? theme.Cream : theme.BasePlum);
        }

        private static string FormatDuration(float fightTime)
        {
            var seconds = Mathf.Max(0f, fightTime);
            return $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
        }

        private void UpdateVictoryPrompt()
        {
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            var size = _results.contentRect.size;
            var promptSize = _victoryPrompt.layout.size;
            if (_camera == null || !(size.x > 0f && size.y > 0f && promptSize.x > 0f && promptSize.y > 0f)) return;

            if (_victoryStatus.text != _victoryZone.PromptStatus) _victoryStatus.text = _victoryZone.PromptStatus;
            var bounds = _victoryZone.FloorBounds;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var visible = _camera.WorldToViewportPoint(bounds.center).z > 0f;
            for (var i = 0; i < 4; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x, bounds.center.y,
                    (i & 2) == 0 ? bounds.min.z : bounds.max.z);
                var viewport = _camera.WorldToViewportPoint(corner);
                var position = new Vector2(viewport.x * size.x, (1f - viewport.y) * size.y);
                min = Vector2.Min(min, position);
                max = Vector2.Max(max, position);
            }
            var ring = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            if (!visible || !ring.Overlaps(new Rect(Vector2.zero, size)))
            {
                _victoryPrompt.style.visibility = Visibility.Hidden;
                return;
            }

            const float margin = 12f;
            var x = Mathf.Clamp(ring.center.x - promptSize.x * 0.5f, margin, size.x - promptSize.x - margin);
            var above = new Rect(x, ring.yMin - promptSize.y - margin, promptSize.x, promptSize.y);
            var below = new Rect(x, ring.yMax + margin, promptSize.x, promptSize.y);
            var sideY = Mathf.Clamp(ring.center.y - promptSize.y * 0.5f, margin, size.y - promptSize.y - margin);
            var left = new Rect(ring.xMin - promptSize.x - margin, sideY, promptSize.x, promptSize.y);
            var right = new Rect(ring.xMax + margin, sideY, promptSize.x, promptSize.y);
            var positionToUse = Fits(above) ? above : Fits(below) ? below : Fits(left) ? left : right;
            _victoryPrompt.style.visibility = Fits(positionToUse) ? Visibility.Visible : Visibility.Hidden;
            _victoryPrompt.style.left = positionToUse.x;
            _victoryPrompt.style.top = positionToUse.y;

            bool Fits(Rect candidate) => candidate.xMin >= margin && candidate.xMax <= size.x - margin
                && candidate.yMin >= margin && candidate.yMax <= size.y - margin
                && !candidate.Overlaps(_results.WorldToLocal(_banner.worldBound));
        }
    }
}
