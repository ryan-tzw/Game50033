namespace Game50033.Examples
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [RequireComponent(typeof(UIDocument))]
    public sealed class ReverberationPlayground : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        [SerializeField] private ReverberationEnergyField fieldPrefab;
        [SerializeField] private ResonanceVisualTuning visuals;
        [SerializeField] private CharacterDefinition[] palette;

        private static readonly ReverberationGlyph[] Glyphs =
        {
            ReverberationGlyph.Amp, ReverberationGlyph.Burst, ReverberationGlyph.Encore,
            ReverberationGlyph.Reprise, ReverberationGlyph.Sustain
        };

        private static readonly Vector2[] Positions =
        {
            new(0.22f, 0.66f), new(0.50f, 0.66f), new(0.78f, 0.66f),
            new(0.36f, 0.32f), new(0.64f, 0.32f)
        };

        private readonly ReverberationEnergyField[] _fields = new ReverberationEnergyField[Glyphs.Length];
        private readonly ResonanceUnifiedVisual[] _effects = new ResonanceUnifiedVisual[Glyphs.Length];
        private readonly Color[] _colours = new Color[Glyphs.Length];
        private VisualElement _view;
        private Button _circle;
        private Button _sector;
        private Button _orbit;
        private Button _slowFlicker;
        private Button _orbitWithFlicker;
        private float _cameraAspect;

        private void OnEnable()
        {
            var document = GetComponent<UIDocument>();
            if (previewCamera == null || fieldPrefab == null || visuals == null || !visuals.UnifiedEnabled
                || document.panelSettings == null || palette == null || palette.Length != Glyphs.Length)
            {
                Debug.LogError("The REV playground requires its camera, panel settings, field prefab, visual tuning and five palette entries.", this);
                enabled = false;
                return;
            }

            _view = new VisualElement { name = "rev-playground", pickingMode = PickingMode.Ignore };
            _view.style.position = Position.Absolute;
            _view.style.left = _view.style.right = _view.style.top = _view.style.bottom = 0;
            document.rootVisualElement.Add(_view);

            var toolbar = new VisualElement { pickingMode = PickingMode.Ignore };
            toolbar.style.position = Position.Absolute;
            toolbar.style.left = 28;
            toolbar.style.top = 24;
            toolbar.style.flexDirection = FlexDirection.Row;
            _circle = new Button(() => SetFootprint(false)) { name = "circle", text = "Circle" };
            _sector = new Button(() => SetFootprint(true)) { name = "sector", text = "Annular sector" };
            toolbar.Add(_circle);
            toolbar.Add(_sector);
            _orbit = new Button(() => SetFootprintMotion(RevFootprintMotion.Orbit)) { name = "orbit", text = "Orbit" };
            _slowFlicker = new Button(() => SetFootprintMotion(RevFootprintMotion.SlowFlicker))
                { name = "slow-flicker", text = "Slow flicker" };
            _orbitWithFlicker = new Button(() => SetFootprintMotion(RevFootprintMotion.OrbitWithSlowFlicker))
                { name = "orbit-slow-flicker", text = "Orbit + Slow Flicker" };
            _orbit.style.marginLeft = 20;
            toolbar.Add(_orbit);
            toolbar.Add(_slowFlicker);
            toolbar.Add(_orbitWithFlicker);
            _view.Add(toolbar);

            for (var i = 0; i < Glyphs.Length; i++)
            {
                var position = Positions[i];
                var hue = palette[i] != null ? palette[i].Tint : Color.white;

                var source = Instantiate(fieldPrefab, Vector3.zero, Quaternion.identity, transform);
                source.name = Glyphs[i] + " sheet source";
                source.ConfigureGameplayAppearance(hue, Color.Lerp(Color.black, hue, 0.35f),
                    previewCamera, default, float.PositiveInfinity);
                // keep the source sheets ticking so the preview reads live field tuning, but only draw their production copies.
                foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff = true;

                _fields[i] = source;
                _colours[i] = hue;
                _effects[i] = ResonanceUnifiedVisual.Create(source.transform, visuals, Glyphs[i]);
                _effects[i].PresentField(source);

                var label = new Label(Glyphs[i].ToString()) { pickingMode = PickingMode.Ignore };
                label.style.position = Position.Absolute;
                label.style.left = Length.Percent((position.x - 0.11f) * 100f);
                label.style.width = Length.Percent(22f);
                label.style.top = Length.Percent((1f - position.y - 0.15f) * 100f);
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.fontSize = 27;
                label.style.color = hue;
                _view.Add(label);
            }

            LayoutSamples();
            SetFootprint(false);
            SetFootprintMotion(visuals.unified.footprintMotion);
        }

        private void Update()
        {
            if (!Mathf.Approximately(_cameraAspect, previewCamera.aspect)) LayoutSamples();
        }

        private void LayoutSamples()
        {
            _cameraAspect = previewCamera.aspect;
            var ground = new Plane(Vector3.up, Vector3.zero);
            for (var i = 0; i < Positions.Length; i++)
            {
                var position = Positions[i];
                var ray = previewCamera.ViewportPointToRay(new Vector3(position.x, position.y, 0f));
                if (ground.Raycast(ray, out var distance))
                    _fields[i].transform.position = ray.GetPoint(distance);
            }
        }

        private void SetFootprint(bool sector)
        {
            const float radius = 1.65f;
            const float inner = 0.55f;
            const float sweep = 178f;
            var direction = new Vector2(0.92f, 0.39f).normalized;
            // centre the visible sector in its grid position while keeping its glyph on the solid band.
            var aimOffset = sector ? direction * ((inner + radius) * 0.5f) : Vector2.zero;
            var shape = new ReverberationFieldShape
            {
                kind = sector ? ReverberationFieldShapeKind.AnnularSector : ReverberationFieldShapeKind.Circle,
                direction = direction,
                origin = -aimOffset,
                innerRadius = sector ? inner : 0,
                outerRadius = radius,
                sweepAngle = sector ? sweep : 360f,
                stretchFactor = 1f
            };

            for (var i = 0; i < _fields.Length; i++)
            {
                _fields[i].SetShape(shape);
                _effects[i].Present(_colours[i], 1f, radius * 2f);
            }

            StyleButton(_circle, !sector);
            StyleButton(_sector, sector);
        }

        private void SetFootprintMotion(RevFootprintMotion motion)
        {
            foreach (var effect in _effects) effect.FootprintMotionOverride = motion;
            StyleButton(_orbit, motion == RevFootprintMotion.Orbit);
            StyleButton(_slowFlicker, motion == RevFootprintMotion.SlowFlicker);
            StyleButton(_orbitWithFlicker, motion == RevFootprintMotion.OrbitWithSlowFlicker);
        }

        private static void StyleButton(Button button, bool selected)
        {
            button.style.minWidth = 155;
            button.style.minHeight = 42;
            button.style.fontSize = 20;
            button.style.color = (Color)new Color32(243, 228, 207, 255);
            Color background = selected ? new Color32(114, 73, 110, 255) : new Color32(51, 43, 59, 255);
            button.style.backgroundColor = background;
        }

        private void OnDisable()
        {
            _view?.RemoveFromHierarchy();
            for (var i = 0; i < _fields.Length; i++)
            {
                if (_fields[i] != null) Destroy(_fields[i].gameObject);
                _fields[i] = null;
                _effects[i] = null;
            }
        }
    }
}
