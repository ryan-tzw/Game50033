#if UNITY_EDITOR
namespace Game50033
{
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.TextCore.Text;
    using UnityEngine.UIElements;

    // TextCore needs textures for inline sprites. Bake from the real UI Toolkit controls and
    // the real HUD tuning, so the dialogue and abilities never need their own versions of the art.
    internal sealed class InlineHudAtlasBaker : MonoBehaviour
    {
        private const string Folder = "Assets/Resources/Sprite Assets/";
        private const string HudFolder = "Assets/Gameplay/UI/GameplayHUD/";
        private const int Scale = 2;
        private const int Spacing = 44;
        private const int Padding = 8;
        private static readonly string[] PromptNames = { "Space", "XboxRT", "PSR2", "Tab", "XboxLT", "PSL2" };

        private GameObject _host;
        private PanelSettings _panel;
        private RenderTexture _target;
        private readonly VisualElement[] _elements = new VisualElement[8];
        private int _frames;

        [MenuItem("Crescendo/Bake Inline HUD Glyphs (Play Mode)", true)]
        private static bool CanBake() => EditorApplication.isPlaying;

        [MenuItem("Crescendo/Bake Inline HUD Glyphs (Play Mode)")]
        public static void Bake()
        {
            var baker = new GameObject("Inline HUD atlas bake").AddComponent<InlineHudAtlasBaker>();
            baker.Build();
        }

        private void Build()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameplayHudTuning>("Assets/Tuning/UI/GameplayHUD.asset");
            var theme = AssetDatabase.LoadAssetAtPath<CrescendoUiTheme>("Assets/Tuning/UI/CrescendoUiTheme.asset");
            var decorations = AssetDatabase.LoadAssetAtPath<CrescendoUiPlaygroundTuning>("Assets/Tuning/UI/CrescendoUiPlayground.asset");
            var panelTemplate = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudFolder + "PlayerHudPanel.uxml");
            _panel = Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(HudFolder + "GameplayHUDPanelSettings.asset"));
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panel.scale = Scale;
            _target = new RenderTexture((Spacing * _elements.Length + Padding * 2) * Scale,
                (Spacing + Padding * 2) * Scale, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _panel.targetTexture = _target;
            var settings = new SerializedObject(_panel);
            settings.FindProperty("m_ClearColor").boolValue = true;
            settings.FindProperty("m_ColorClearValue").colorValue = Color.clear;
            settings.ApplyModifiedPropertiesWithoutUndo();

            _host = new GameObject("Canonical HUD glyphs");
            _host.SetActive(false);
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _host.SetActive(true);
            var root = document.rootVisualElement;
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(HudFolder + "GameplayHUD.uss"));
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Gameplay/UI/Shared/CrescendoUI.uss"));

            for (int i = 0; i < 3; i++)
            {
                var dodge = new HudAbilityIcon();
                dodge.Configure(tuning, true, compactFrame: true);
                dodge.SetAppearance(tuning.Foreground, null, null, true, i == 0 ? "" : i == 1 ? "RT" : "R2",
                    i == 0 ? tuning.space : null, false, i == 2);
                _elements[i] = dodge.Q(className: "hud-prompt");
            }

            var abilities = new InstrumentAbilitiesView(theme, decorations, tuning, null);
            for (int i = 0; i < 3; i++)
            {
                var panel = new PlayerHudPanel(null, tuning, panelTemplate, abilities);
                panel.SetInspectionPrompt(i == 0, i == 2);
                _elements[i + 3] = panel.Q("inspect-key-badge");
            }

            _elements[6] = HudAbilityIcon.CreatePreviewBadge(tuning, AbilityInteraction.Reverberation, tuning.interactionBadgeSize);
            _elements[7] = HudAbilityIcon.CreatePreviewBadge(tuning, AbilityInteraction.Resonance, tuning.interactionBadgeSize);
            for (int i = 0; i < _elements.Length; i++)
            {
                var element = _elements[i];
                element.RemoveFromHierarchy();
                element.style.position = Position.Absolute;
                element.style.left = Padding + Spacing * i;
                element.style.top = Padding;
                element.style.bottom = StyleKeyword.Auto;
                root.Add(element);
            }
        }

        private void Update()
        {
            // The panel needs a render after its layout and font atlas have settled.
            if (++_frames < 8) return;
            var pixels = new Texture2D(_target.width, _target.height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = _target;
                pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
                var source = pixels.GetPixels32();
                BakePrompts(source);
                BakeInteractionBadges(source);
                Debug.Log("Baked inline glyphs from the gameplay HUD.");
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(pixels);
                Destroy(gameObject);
            }
        }

        private (Color32[] Colors, int Width, int Height) ReadGlyph(Color32[] source, int index)
        {
            var element = _elements[index];
            var bounds = element.worldBound;
            // Trigger art intentionally extends beyond the layout box in the combat HUD.
            var trigger = element.Q("kenney-trigger-art");
            if (trigger != null)
            {
                var art = trigger.worldBound;
                bounds = Rect.MinMaxRect(Mathf.Min(bounds.xMin, art.xMin), Mathf.Min(bounds.yMin, art.yMin),
                    Mathf.Max(bounds.xMax, art.xMax), Mathf.Max(bounds.yMax, art.yMax));
            }
            int width = Mathf.RoundToInt(bounds.width * Scale);
            int height = Mathf.RoundToInt(bounds.height * Scale);
            int x = Mathf.RoundToInt(bounds.xMin * Scale);
            int y = _target.height - Mathf.RoundToInt(bounds.yMax * Scale);
            if (width <= 0 || height <= 0) throw new InvalidOperationException($"HUD glyph {index} has no layout.");
            var colors = new Color32[width * height];
            for (int row = 0; row < height; row++)
                Array.Copy(source, (y + row) * _target.width + x, colors, row * width, width);
            if (!Array.Exists(colors, pixel => pixel.a > 0)) throw new InvalidOperationException($"HUD glyph {index} was not rendered.");
            return (colors, width, height);
        }

        private void BakePrompts(Color32[] source)
        {
            const string atlasName = "TutorialInputIcons";
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAsset>(Folder + atlasName + ".asset");
            var serialized = new SerializedObject(atlas);
            var characters = serialized.FindProperty("m_SpriteCharacterTable");
            var glyphs = serialized.FindProperty("m_SpriteGlyphTable");
            characters.arraySize = glyphs.arraySize = PromptNames.Length;
            var output = new Texture2D(512, 128, TextureFormat.RGBA32, false);
            output.SetPixels32(new Color32[output.width * output.height]);
            int offset = 2;
            for (int i = 0; i < PromptNames.Length; i++)
            {
                var (colors, width, height) = ReadGlyph(source, i);
                output.SetPixels32(offset, 2, width, height, colors);
                var character = characters.GetArrayElementAtIndex(i);
                character.FindPropertyRelative("m_Name").stringValue = PromptNames[i];
                character.FindPropertyRelative("m_Scale").floatValue = 1.02f;
                var glyph = glyphs.GetArrayElementAtIndex(i);
                var rectangle = glyph.FindPropertyRelative("m_GlyphRect");
                rectangle.FindPropertyRelative("m_X").intValue = offset;
                rectangle.FindPropertyRelative("m_Y").intValue = 2;
                rectangle.FindPropertyRelative("m_Width").intValue = width;
                rectangle.FindPropertyRelative("m_Height").intValue = height;
                var metrics = glyph.FindPropertyRelative("m_Metrics");
                metrics.FindPropertyRelative("m_Width").floatValue = width;
                metrics.FindPropertyRelative("m_Height").floatValue = height;
                metrics.FindPropertyRelative("m_HorizontalBearingY").floatValue = height;
                metrics.FindPropertyRelative("m_HorizontalAdvance").floatValue = width + Scale * 2;
                offset += width + 4;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Write(atlasName, output);
        }

        private void BakeInteractionBadges(Color32[] source)
        {
            const string atlasName = "AbilityKeywordIcons";
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAsset>(Folder + atlasName + ".asset");
            var output = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            output.LoadImage(File.ReadAllBytes(Folder + atlasName + ".png"));
            for (int i = 0; i < 2; i++)
            {
                var (colors, width, height) = ReadGlyph(source, i + 6);
                var glyph = atlas.spriteGlyphTable[i].glyphRect;
                // Transfer only REV and RES. Leave the five other designs untouched.
                var badge = new Texture2D(width, height, TextureFormat.RGBA32, false);
                badge.SetPixels32(colors);
                badge.Apply();
                var scaled = new Color[glyph.width * glyph.height];
                for (int row = 0; row < glyph.height; row++)
                    for (int col = 0; col < glyph.width; col++)
                        scaled[row * glyph.width + col] = badge.GetPixelBilinear((col + 0.5f) / glyph.width, (row + 0.5f) / glyph.height);
                output.SetPixels(glyph.x, glyph.y, glyph.width, glyph.height, scaled);
                Destroy(badge);
            }
            Write(atlasName, output);
        }

        private static void Write(string atlasName, Texture2D texture)
        {
            string path = Folder + atlasName + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            AssetDatabase.SaveAssets();
            Destroy(texture);
        }

        private void OnDestroy()
        {
            if (_host) Destroy(_host);
            if (_panel) Destroy(_panel);
            if (_target) Destroy(_target);
        }
    }
}
#endif
