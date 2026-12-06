namespace Game50033
{
    using System.Globalization;
    using UnityEngine;
    using UnityEngine.UIElements;
    using LegacyImage = UnityEngine.UI.Image;
    using LegacyText = UnityEngine.UI.Text;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultMenu : MonoBehaviour
    {
        [SerializeField] private EncounterManager encounterManager;
        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning decorations;
        [SerializeField] private Font musicFont;
        [SerializeField] private Sprite[] playerImage;
        // The original results prefabs still supply the instrument and achievement artwork.
        [SerializeField] private GameObject[] playerPrefab;
        [SerializeField] private GameObject[] achievementPrefab;

        private Label _continueText;
        private bool _decorated;
        private VisualElement _results;
        private VisualElement _victoryBanner;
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

            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            var results = root.Q("results");
            if (results == null) return;

            var victory = encounterManager.BattleOutcome == "VICTORY";
            results.EnableInClassList("results--victory", victory);
            results.EnableInClassList("results--defeat", !victory);
            if (victory)
            {
                ShowVictory(results);
                return;
            }

            var content = root.Q("result-content");
            var frame = root.Q("result-frame");
            var accent = theme.MutedText;
            frame.Insert(0, CrescendoDecorations.Backing(decorations.panel, decorations.backing,
                decorations.backingMaterial, accent, edgeScale: 0.42f));
            var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.MutedText);
            surface.AddToClassList("result-surface");
            surface.pickingMode = PickingMode.Ignore;
            surface.Add(CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial, accent,
                0.28f, animate: false));
            frame.Add(surface);
            surface.Add(content);
            _decorated = true;

            var title = root.Q<Label>("outcome");
            title.text = "Defeat";
            CrescendoDecorations.StyleText(title, theme.Heading, theme.Cream);
            var grade = encounterManager.GetBattleScoreGrade();
            var gradeFace = root.Q<Label>("grade");
            gradeFace.text = grade;
            CrescendoDecorations.StyleText(gradeFace, theme.Heading, theme.Cream);
            SetDuration(root.Q<Label>("time"));
            AddDefeatMotif(root.Q("grade-group"));

            var prompt = root.Q("result-continue");
            var highlight = CrescendoDecorations.Strip(new Label { pickingMode = PickingMode.Ignore },
                decorations.highlight, CrescendoDecorations.Alpha(theme.SecondarySurface, 0.6f));
            highlight.AddToClassList("result-continue-highlight");
            prompt.Insert(0, highlight);
            _continueText = root.Q<Label>("continue");
            CrescendoDecorations.StyleText(_continueText, theme.Label, theme.Cream);
            root.Q("continue-icon").style.unityBackgroundImageTintColor = theme.Cream;
            var session = FindFirstObjectByType<GameSession>();
            var players = root.Q("result-players");
            if (session == null) return;
            foreach (var player in session.Players)
                if (player != null && player.Character != null)
                    players.Add(BuildPlayerCard(player));
        }

        private void OnDisable()
        {
            if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(false);
            if (_awardHud != null) _awardHud.ClearVictoryAwards();
            _results?.UnregisterCallback<GeometryChangedEvent>(ResizeVictoryBanner);
            _results = _victoryBanner = _victoryPrompt = null;
            _continueText = _victoryStatus = null;
            _victoryZone = null;
            _awardHud = null;
            _camera = null;
            _decorated = false;
            _bannerRevision = -1;
        }

        private void LateUpdate()
        {
            if (_decorated) CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            if (_victoryBanner != null && _bannerRevision != decorations.Revision) RefreshVictoryBanner();
            if (_victoryZone != null) UpdateVictoryPrompt();
        }

        internal void SetContinueText(string text)
        {
            if (_continueText != null) _continueText.text = text;
        }

        private void ShowVictory(VisualElement results)
        {
            _results = results;
            _victoryBanner = results.Q("victory-banner");
            _victoryPrompt = results.Q("victory-prompt");
            _victoryStatus = results.Q<Label>("victory-status");
            _continueText = results.Q<Label>("victory-continue");
            _decorated = true;

            RefreshVictoryBanner();
            SetDuration(results.Q<Label>("victory-time"));

            _victoryPrompt.style.backgroundColor = CrescendoDecorations.Alpha(theme.BasePlum, 0.94f);
            _victoryPrompt.style.borderTopColor = _victoryPrompt.style.borderRightColor =
                _victoryPrompt.style.borderBottomColor = _victoryPrompt.style.borderLeftColor =
                    CrescendoDecorations.Alpha(theme.Coral, 0.82f);
            CrescendoDecorations.StyleText(_continueText, theme.Body, theme.Cream);
            CrescendoDecorations.StyleText(_victoryStatus, theme.Label, theme.Coral);

            _victoryZone = FindFirstObjectByType<VictoryReadyZone>();
            if (_victoryZone != null) _victoryZone.SetToolkitPromptVisible(true);

            _awardHud = FindFirstObjectByType<GameplayHUD>();
            if (_awardHud == null) return;
            _awardHud.ShowVictoryAwards(encounterManager.HealthAwardRecipient, encounterManager.ResonanceAwardRecipient);
        }

        private void RefreshVictoryBanner()
        {
            _bannerRevision = decorations.Revision;
            var tune = decorations.victoryBanner;
            _victoryBanner.style.top = tune.top;
            ScaleVictoryBanner(_results.contentRect.width);
            _results.UnregisterCallback<GeometryChangedEvent>(ResizeVictoryBanner);
            _results.RegisterCallback<GeometryChangedEvent>(ResizeVictoryBanner);

            var art = _victoryBanner.Q("victory-decoration");
            art.Clear();
            AddVictoryInk(art, new Vector2(264f, 143f) + tune.splotchOffset, tune.splotchSize,
                tune.splotch, tune.splotchRadius, theme.Coral, tune.edgeDitherWidth);
            art.Add(CrescendoDecorations.Staff(tune.staff, musicFont, theme.Cream,
                tune.staffWidth, 68f, theme.BasePlum, theme.BasePlum, 2.8f, theme.BasePlum));

            StyleVictoryInk("victory-title", "Victory", tune.titleSize, tune.titleOutline);
            StyleVictoryInk("victory-grade", encounterManager.GetBattleScoreGrade(), tune.gradeSize, tune.gradeOutline);
            var duration = _victoryBanner.Q("victory-duration");
            duration.Q("victory-duration-ink")?.RemoveFromHierarchy();
            var ink = CrescendoDecorations.Backing(decorations.panel, tune.durationInk,
                decorations.backingMaterial, theme.BasePlum, cornerRadius: 10f, fillInterior: true);
            ink.name = "victory-duration-ink";
            duration.Insert(0, ink);
            duration.Q<Label>("victory-time").style.fontSize = tune.durationSize;
        }

        private void ResizeVictoryBanner(GeometryChangedEvent evt) => ScaleVictoryBanner(evt.newRect.width);

        private void ScaleVictoryBanner(float viewportWidth)
        {
            var tune = decorations.victoryBanner;
            var width = _victoryBanner.resolvedStyle.width;
            var scale = viewportWidth > 0f && width > 0f
                ? Mathf.Min(tune.scale, viewportWidth * 0.96f / width)
                : tune.scale;
            _victoryBanner.style.scale = new Scale(Vector2.one * scale);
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

        private void StyleVictoryInk(string name, string text, float size, float outline)
        {
            var offset = decorations.victoryBanner.overprintOffset;
            SetLayer("-cream-silhouette", theme.BasePlum, Vector2.zero, outline);
            SetLayer("-ink-silhouette", theme.BasePlum, offset, outline);
            SetLayer("-ink", theme.BasePlum, offset, 0f);
            SetLayer(string.Empty, theme.Cream, Vector2.zero, 0f);

            void SetLayer(string suffix, Color tint, Vector2 position, float outlineWidth)
            {
                var layer = _victoryBanner.Q<Label>(name + suffix);
                layer.text = text;
                CrescendoDecorations.StyleText(layer, theme.Heading, tint);
                layer.style.fontSize = size;
                layer.style.translate = new Translate(position.x, position.y);
                layer.style.unityTextOutlineColor = theme.BasePlum;
                layer.style.unityTextOutlineWidth = outlineWidth;
            }
        }

        private void SetDuration(Label label)
        {
            var seconds = Mathf.Max(0f, encounterManager.FightTime);
            label.text = $"Battle duration  {(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
            CrescendoDecorations.StyleText(label, theme.Numbers, theme.Cream);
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
                && !candidate.Overlaps(_results.WorldToLocal(_victoryBanner.worldBound));
        }

        private void AddDefeatMotif(VisualElement gradeGroup)
        {
            var staff = new CrescendoDecorations.StaffStyle
            {
                position = new Vector2(83f, 26f),
                waveHeight = 4f,
                lineSpacing = 5f,
                lineCount = 3,
                noteSize = 27f,
                clefSize = 64f,
                opacity = 0.28f,
                endFade = 0.26f,
                glyphs = new[] { CrescendoDecorations.MusicalGlyph.EighthNote },
                glyphPositions = new[] { 0.09f, 0.5f, 0.87f }
            };
            gradeGroup.Insert(0, CrescendoDecorations.Staff(staff, musicFont, theme.Cream, 242f, 80f, theme.Coral));
        }

        private VisualElement BuildPlayerCard(Player player)
        {
            var character = player.Character;
            var accent = character.Tint;
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("result-player");
            card.style.backgroundColor = CrescendoDecorations.Alpha(theme.SecondarySurface, 0.8f);
            var edge = CrescendoDecorations.Alpha(accent, 0.65f);
            card.style.borderTopColor = card.style.borderBottomColor =
                card.style.borderLeftColor = card.style.borderRightColor = edge;

            var illustration = new VisualElement { pickingMode = PickingMode.Ignore };
            illustration.AddToClassList("result-player-art");
            card.Add(illustration);
            var instrumentIndex = character.DisplayName switch
            {
                "Cymbals" => 0,
                "Guitar" => 1,
                "Flute" => 2,
                "Trombone" => 3,
                _ => -1
            };
            var images = instrumentIndex >= 0 && instrumentIndex < playerPrefab.Length && playerPrefab[instrumentIndex] != null
                ? playerPrefab[instrumentIndex].GetComponentsInChildren<LegacyImage>(true) : null;
            var playerArt = playerImage.Length > 0 && playerImage[0] != null ? playerImage[0] : character.Sprite;
            illustration.Add(SpriteImage(playerArt, accent, "result-player-sprite"));
            if (images != null && images.Length > 1)
                illustration.Add(SpriteImage(images[1].sprite, images[1].color, "result-player-instrument"));

            card.Add(Text(character.DisplayName, theme.Heading, accent, "result-player-name"));
            var damage = encounterManager.GetPlayerTotalDMG(player).ToString("N0", CultureInfo.CurrentCulture);
            card.Add(Text($"{damage} dmg", theme.Numbers, theme.Cream, "result-player-damage"));

            var award = new VisualElement { pickingMode = PickingMode.Ignore };
            award.AddToClassList("result-award");
            card.Add(award);
            var index = encounterManager.GetPlayerAchievements(player);
            if (index < 0 || index >= achievementPrefab.Length || achievementPrefab[index] == null)
                return card;

            var prefab = achievementPrefab[index];
            var awardName = prefab.GetComponentInChildren<LegacyText>(true);
            if (awardName == null) return card;
            award.style.backgroundColor = CrescendoDecorations.Alpha(Color.Lerp(theme.SecondarySurface, accent, 0.27f), 0.95f);
            if (index == 0)
            {
                // Give the damage award the same weight as the other awards.
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("result-award-icon");
                icon.AddToClassList("result-award-icon--damage");
                icon.style.unityBackgroundImageTintColor = theme.Cream;
                award.Add(icon);
            }
            else
            {
                var awardArt = prefab.GetComponentInChildren<LegacyImage>(true);
                if (awardArt != null && awardArt.sprite != null)
                    award.Add(SpriteImage(awardArt.sprite, awardArt.color, "result-award-icon"));
            }
            award.Add(Text(awardName.text, theme.Label, theme.Cream, "result-award-label"));
            return card;
        }

        private static Image SpriteImage(Sprite sprite, Color tint, string style)
        {
            var image = new Image { sprite = sprite, tintColor = tint, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList(style);
            return image;
        }

        private static Label Text(string value, CrescendoUiTheme.Typography role, Color color, string style)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            CrescendoDecorations.StyleText(label, role, color);
            return label;
        }
    }
}
