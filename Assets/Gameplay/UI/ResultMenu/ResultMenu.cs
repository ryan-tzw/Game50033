namespace Game50033
{
    using System.Linq;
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
        private bool _victory;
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

            BindView(document.rootVisualElement, encounterManager.BattleOutcome == "VICTORY",
                encounterManager.GetBattleScoreGrade(), encounterManager.FightTime);
            if (_results == null) return;
            if (_victory)
            {
                _victoryZone = FindFirstObjectByType<VictoryReadyZone>();
                if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(true);
            }

            _awardHud = FindFirstObjectByType<GameplayHUD>();
            if (_awardHud != null)
            {
                _awardHud.EnableResultsLayout();
                if (_victory)
                    _awardHud.ShowResultAwards(encounterManager.HealthAwardRecipient, encounterManager.ResonanceAwardRecipient);
            }
            if (!_victory) ShowDefeatAwards(_results.Q("defeat-awards"));
        }

        private void BindView(VisualElement root, bool victory, string grade, float fightTime)
        {
            root.pickingMode = PickingMode.Ignore;
            var results = root.Q("results");
            if (results == null) return;

            _results = results;
            _banner = results.Q("victory-banner");
            _victory = victory;
            _grade = grade;
            results.EnableInClassList("results--victory", _victory);
            results.EnableInClassList("results--defeat", !_victory);

            if (_victory) ShowVictory(results);
            else ShowDefeat(results);

            SetDuration(_banner.Q<Label>("victory-time"), fightTime);
            RefreshBanner();
            var transitions = decorations.transitions;
            if (transitions == null) return;
            if (victory)
                new CrescendoPanelTransition(_banner, transitions).SetVisible(true, transitions.resultDuration);
            else
            {
                var frame = results.Q("result-frame");
                new CrescendoPanelTransition(frame, transitions).SetVisible(true, transitions.resultDuration);
                PlayDefeatBannerEntrance(transitions);
            }
        }

        private void PlayDefeatBannerEntrance(CrescendoTransitionTuning tuning)
        {
            if (tuning.resultDuration <= 0f) return;
            var decoration = _banner.Q("victory-decoration");
            var layers = new[]
            {
                decoration[1], decoration[0], _banner.Q(className: "victory-title-group"),
                _banner.Q(className: "victory-grade-group"), _banner.Q("victory-duration")
            };
            var restOpacity = new StyleFloat[layers.Length];
            var restScale = new StyleScale[layers.Length];
            for (var i = 0; i < layers.Length; i++)
            {
                restOpacity[i] = layers[i].style.opacity;
                restScale[i] = layers[i].style.scale;
            }
            var impact = tuning.defeatImpact;
            var start = Time.unscaledTime;
            IVisualElementScheduledItem animation = null;
            void Animate()
            {
                var elapsed = (Time.unscaledTime - start) / tuning.resultDuration;
                for (var i = 0; i < layers.Length; i++)
                {
                    var layer = layers[i];
                    var delay = tuning.resultStagger * i * 0.5f;
                    var progress = Mathf.InverseLerp(delay, 1f, elapsed);
                    var opacity = restOpacity[i].keyword == StyleKeyword.Undefined ? restOpacity[i].value : 1f;
                    layer.style.opacity = progress < 1f ? opacity * Mathf.Clamp01(progress * 3f) : restOpacity[i];
                    if (i == 4) continue;
                    var overshoot = i is 2 or 3 ? tuning.resultOvershoot : tuning.resultOvershoot * 0.4f;
                    var scale = Mathf.Lerp(1f - impact * 0.18f, 1f, Mathf.SmoothStep(0f, 1f, progress))
                        + Mathf.Sin(Mathf.PI * progress) * overshoot * impact;
                    layer.style.scale = progress < 1f ? new Scale(Vector3.one * scale) : restScale[i];
                }
                if (elapsed >= 1f) animation?.Pause();
            }
            Animate();
            animation = _banner.schedule.Execute(Animate).Every(0);
        }

        internal void ShowPreview(VisualElement root, CrescendoUiTheme uiTheme, CrescendoUiPlaygroundTuning uiTuning,
            Font notationFont, Sprite seatedPose, GameObject[] instruments, CharacterDefinition[] roster, bool victory)
        {
            theme = uiTheme;
            decorations = uiTuning;
            musicFont = notationFont;
            playerImage = new[] { (Sprite)null, seatedPose };
            playerPrefab = instruments;
            BindView(root, victory, victory ? "A" : "F", 128f);
            if (victory)
            {
                SetContinueText("Everyone stand in the glowing circle to continue.");
                _victoryStatus.text = "2/4 ready";
                _victoryPrompt.style.left = new Length(66f, LengthUnit.Percent);
                _victoryPrompt.style.top = new Length(64f, LengthUnit.Percent);
                _victoryPrompt.style.visibility = Visibility.Visible;
                return;
            }

            var awards = _results.Q("defeat-awards");
            for (var i = 0; i < roster.Length; i++)
            {
                var character = roster[i];
                if (character == null) continue;
                var entry = new VisualElement { pickingMode = PickingMode.Ignore };
                entry.AddToClassList("defeat-award-player");
                entry.Add(BuildDefeatedPlayerArt(character, character.Tint));
                entry.Add(ResultAwardBadge.Create(character.Tint, i == 0, i == 1, theme, decorations, defeat: true));
                awards.Add(entry);
            }
            SetDefeatReadyCount(2, roster.Length);
        }

        private Color DefeatAccent => Color.Lerp(theme.Coral, theme.MutedText, 0.35f);

        private void ShowDefeat(VisualElement results)
        {
            var frame = results.Q("result-frame");
            var content = results.Q("result-content");
            var accent = DefeatAccent;
            frame.Insert(0, CrescendoDecorations.Backing(decorations.panel, decorations.backing,
                decorations.backingMaterial, accent, edgeScale: 0.65f, motionScale: decorations.defeatMotionScale));
            var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
            surface.AddToClassList("result-surface");
            surface.pickingMode = PickingMode.Ignore;
            surface.Add(CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial, accent,
                0.34f, animate: false));
            frame.Add(surface);
            surface.Add(content);
            content.Insert(0, _banner);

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

        private void ShowDefeatAwards(VisualElement awards)
        {
            var session = FindFirstObjectByType<GameSession>();
            if (session == null) return;

            foreach (var player in session.Players.Where(player => player != null).OrderBy(player => player.PlayerIndex))
            {
                var entry = new VisualElement { pickingMode = PickingMode.Ignore, name = $"defeat-award-player-{player.PlayerIndex}" };
                entry.AddToClassList("defeat-award-player");

                entry.Add(BuildDefeatedPlayerArt(player.Character, player.PlayerColor));
                entry.Add(ResultAwardBadge.Create(player, encounterManager.HealthAwardRecipient,
                    encounterManager.ResonanceAwardRecipient, theme, decorations, defeat: true));
                awards.Add(entry);
            }
        }

        private VisualElement BuildDefeatedPlayerArt(CharacterDefinition character, Color fallbackTint)
        {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("defeat-award-art");
            var seatedPose = playerImage != null && playerImage.Length > SeatedPoseIndex ? playerImage[SeatedPoseIndex] : null;
            var body = seatedPose != null ? seatedPose : character?.Sprite;
            art.Add(SpriteImage(body, character != null ? character.Tint : fallbackTint, "defeat-player-sprite"));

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
            if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(false);
            if (_awardHud != null) _awardHud.ClearResultAwards();
            _results?.UnregisterCallback<GeometryChangedEvent>(ResizeBanner);
            _results = _banner = _victoryPrompt = null;
            _continueText = _victoryStatus = null;
            _defeatButtons = null;
            _victoryZone = null;
            _awardHud = null;
            _camera = null;
            _victory = false;
            _bannerRevision = -1;
        }

        private void LateUpdate()
        {
            if (_banner == null) return;
            InputPromptGlyphs.RefreshAlternatives(_defeatButtons, "E", "A", theme);
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            if (_bannerRevision != decorations.Revision) RefreshBanner();
            if (_victoryZone != null) UpdateVictoryPrompt();
        }

        internal void SetContinueText(string text)
        {
            if (_continueText != null) _continueText.text = text;
        }

        internal void SetDefeatReadyCount(int ready, int total) =>
            SetContinueText($"Return to the lobby  ({ready}/{total} ready)");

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
            AddVictoryInk(art, new Vector2(264f, 143f) + tune.splotchOffset, tune.splotchSize,
                tune.splotch, tune.splotchRadius, _victory ? theme.Coral : DefeatAccent, tune.edgeDitherWidth);

            StyleOutcomeInk("victory-title", _victory ? "Victory" : "Defeat", tune.titleSize, tune.titleOutline);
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

        private void AddVictoryInk(VisualElement target, Vector2 center, Vector2 size,
            CrescendoDecorations.BackingStyle style, float radius, Color color, float edgeDitherWidth)
        {
            var patch = new VisualElement { pickingMode = PickingMode.Ignore };
            patch.style.position = Position.Absolute;
            patch.style.left = center.x - size.x * 0.5f;
            patch.style.top = center.y - size.y * 0.5f;
            patch.style.width = size.x;
            patch.style.height = size.y;
            patch.Add(CrescendoDecorations.Backing(decorations.panel, style, decorations.backingMaterial,
                color, cornerRadius: radius, fillInterior: true, edgeDitherWidth: edgeDitherWidth));
            target.Add(patch);
        }

        private void StyleOutcomeInk(string name, string text, float size, float outline)
        {
            var offset = decorations.victoryBanner.overprintOffset;
            SetLayer("-cream-silhouette", theme.BasePlum, Vector2.zero, outline);
            SetLayer("-ink-silhouette", theme.BasePlum, offset, outline);
            SetLayer("-ink", theme.BasePlum, offset, 0f);
            SetLayer(string.Empty, theme.Cream, Vector2.zero, 0f);

            void SetLayer(string suffix, Color tint, Vector2 position, float outlineWidth)
            {
                var layer = _banner.Q<Label>(name + suffix);
                layer.text = text;
                CrescendoDecorations.StyleText(layer, theme.Heading, tint);
                layer.style.fontSize = size;
                layer.style.translate = new Translate(position.x, position.y);
                layer.style.unityTextOutlineColor = theme.BasePlum;
                layer.style.unityTextOutlineWidth = outlineWidth;
            }
        }

        private void SetDuration(Label label, float fightTime)
        {
            var seconds = Mathf.Max(0f, fightTime);
            label.text = $"Battle duration  {(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
            CrescendoDecorations.StyleText(label, theme.Numbers, _victory ? theme.Cream : theme.BasePlum);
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
