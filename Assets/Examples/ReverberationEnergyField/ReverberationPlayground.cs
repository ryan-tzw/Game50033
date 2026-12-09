namespace Game50033.Examples
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UIElements;

    [RequireComponent(typeof(UIDocument))]
    public sealed class ReverberationPlayground : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        [SerializeField] private ReverberationEnergyField fieldPrefab;
        [SerializeField] private ResonanceVisualTuning visuals;
        [SerializeField] private CharacterDefinition[] palette;
        [SerializeField] private GuitarTuning guitar;
        [SerializeField] private CymbalsTuning cymbals;
        [SerializeField] private FluteTuning flute;
        [SerializeField] private TromboneTuning trombone;

        private enum Footprint { GenericCircle, GuitarDefensive, GuitarSpecial, FluteSpecial, TromboneSpecial, CymbalsParry }

        private static readonly ReverberationGlyph[] Glyphs =
        {
            ReverberationGlyph.Amp, ReverberationGlyph.Burst, ReverberationGlyph.Encore,
            ReverberationGlyph.Reprise, ReverberationGlyph.Sustain
        };
        private static readonly Vector2[] Positions =
        {
            new(.18f, .60f), new(.50f, .60f), new(.82f, .60f), new(.30f, .23f), new(.70f, .23f)
        };
        private static readonly float[] Speeds = { .1f, .25f, .5f, 1f };
        private static readonly string[] Footprints =
        {
            "Generic circle", "Guitar Defensive", "Guitar Special", "Flute Special", "Trombone Special", "Cymbals Parry"
        };
        private const float TimelineDuration = 3.85f;
        private const float Frame = 1f / 60f;
        private const float SustainDuration = 3f;

        private sealed class Sample
        {
            internal ReverberationEnergyField Field;
            internal ResonanceUnifiedVisual Body;
            internal ResonanceActivationVisual Contact, Release, Motes, Reaction, Reconstruction;
            internal Transform Origin;
            internal Label Label;
            internal Color Tint;

            internal void StopEffects()
            {
                if (Contact) Contact.Stop();
                if (Motes) Motes.Stop();
                if (Reconstruction) Reconstruction.Stop();
                if (Release) Release.Stop();
                if (Reaction) Reaction.Stop();
                Contact = Release = Motes = Reaction = Reconstruction = null;
            }
        }

        private readonly Sample[] _samples = new Sample[Glyphs.Length];
        private VisualElement _view;
        private Slider _timeline;
        private Label _clock, _naturalLabel;
        private Button _play;
        private Footprint _footprint;
        private RevFootprintMotion _sparks;
        private bool _playing, _loop, _armed, _built, _centreContact;
        private bool _showField = true, _showContact = true, _showMotes = true, _showRelease = true, _showReaction = true;
        private int _selected = -1, _incoming, _incomingColour;
        private float _time, _speed = 1f, _baseSize, _aspect;
        private Vector3 _incomingDirection, _aimOffset;
        private ReverberationFieldShape _shape;
        private Vector3[] _edges;
        private float _reach;

        private void OnEnable()
        {
            var document = GetComponent<UIDocument>();
            if (!previewCamera || !fieldPrefab || !visuals || !visuals.UnifiedEnabled
                || !ResonanceActivationVisual.IsAvailable(visuals) || !document.panelSettings
                || palette == null || palette.Length != Glyphs.Length || Array.Exists(palette, x => !x)
                || !guitar || !flute || !trombone || !cymbals)
            {
                Debug.LogError("The RES/REV playground requires its camera, panel, production visuals and instrument tuning.", this);
                enabled = false;
                return;
            }

            _time = 0f;
            _armed = _playing = _built = false;
            _baseSize = previewCamera.orthographicSize;
            _sparks = visuals.unified.footprintMotion;
            BuildControls(document.rootVisualElement);
            for (int i = 0; i < _samples.Length; ++i)
            {
                var field = Instantiate(fieldPrefab, transform);
                field.name = Glyphs[i] + " sheet source";
                foreach (var renderer in field.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff = true;
                var origin = new GameObject("Reaction origin").transform;
                origin.SetParent(field.transform, false);
                var body = ResonanceUnifiedVisual.Create(field.transform, visuals, Glyphs[i]);
                body.PresentField(field);
                var label = new Label(Glyphs[i].ToString()) { pickingMode = PickingMode.Ignore };
                label.style.position = Position.Absolute;
                label.style.width = Length.Percent(20f);
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.fontSize = 21;
                _view.Insert(0, label);
                _samples[i] = new Sample { Field = field, Origin = origin, Body = body, Label = label };
            }
            Layout();
        }

        private void BuildControls(VisualElement root)
        {
            _view = new VisualElement { pickingMode = PickingMode.Ignore };
            _view.style.position = Position.Absolute;
            _view.style.left = _view.style.right = _view.style.top = _view.style.bottom = 0;
            root.Add(_view);

            var controls = new VisualElement();
            controls.style.paddingLeft = controls.style.paddingRight = 12;
            controls.style.paddingTop = controls.style.paddingBottom = 5;
            controls.style.backgroundColor = new Color(.10f, .08f, .13f, .95f);
            controls.style.color = Color.white;
            _view.Add(controls);

            var transport = Row(controls);
            _play = AddButton(transport, "Play", TogglePlayback);
            AddButton(transport, "Replay", () => { Seek(0f); _playing = true; });
            AddButton(transport, "Available field", () => { _playing = _armed = _built = false; _time = 0f; });
            AddButton(transport, "−1 frame", () => Step(-Frame));
            AddButton(transport, "+1 frame", () => Step(Frame));
            Dropdown(transport, new[] { "0.1×", "0.25×", "0.5×", "1×" }, 3, x => _speed = Speeds[x]);
            Toggle(transport, "Loop", _loop, x => _loop = x);
            _timeline = new Slider(0f, TimelineDuration);
            _timeline.style.flexGrow = 1;
            _timeline.RegisterValueChangedCallback(evt => { _playing = false; Seek(evt.newValue); });
            transport.Add(_timeline);
            _clock = new Label();
            _clock.style.minWidth = 72;
            transport.Add(_clock);

            var options = Row(controls);
            Dropdown(options, new[] { "All five", "Amp", "Burst", "Encore", "Reprise", "Sustain" },
                _selected + 1, x => { _selected = x - 1; Layout(); });
            Dropdown(options, Footprints, (int)_footprint, x => { _footprint = (Footprint)x; Layout(); });
            Dropdown(options, new[] { "Edge contact", "Central contact" }, _centreContact ? 1 : 0,
                x => { _centreContact = x == 1; _built = false; });
            Dropdown(options, new[] { "From left", "From right", "From near", "From far" },
                _incoming, x => { _incoming = x; _built = false; });
            Dropdown(options, new[] { "Guitar incoming", "Cymbals incoming", "Trombone incoming", "Flute incoming" },
                _incomingColour, x => { _incomingColour = x; _built = false; });
            Dropdown(options, new[] { "Orbit", "Slow flicker", "Orbit + slow flicker" },
                (int)_sparks, x => _sparks = (RevFootprintMotion)x);

            var layers = Row(controls);
            Toggle(layers, "Field", _showField, x => _showField = x);
            Toggle(layers, "Contact", _showContact, x => _showContact = x);
            Toggle(layers, "Motes", _showMotes, x => _showMotes = x);
            Toggle(layers, "Release", _showRelease, x => _showRelease = x);
            Toggle(layers, "REV reaction", _showReaction, x => _showReaction = x);
            _naturalLabel = new Label();
            layers.Add(_naturalLabel);
        }

        private void Layout()
        {
            _aspect = previewCamera.aspect;
            var heading = previewCamera.transform.right;
            heading.y = 0f;
            heading.Normalize();
            _shape = _footprint switch
            {
                Footprint.GuitarDefensive => guitar.defensive.RevFootprint(heading),
                Footprint.GuitarSpecial => ReverberationFieldShape.Circle(guitar.special.radius),
                Footprint.FluteSpecial => ReverberationFieldShape.Circle(flute.special.revFieldRadius),
                Footprint.TromboneSpecial => ReverberationFieldShape.Capsule(heading,
                    Mathf.Max(.01f, trombone.special.beamWidth), trombone.special.projectile.maximumDistance),
                Footprint.CymbalsParry => cymbals.parry.RevFootprint(heading),
                _ => ReverberationFieldShape.Circle(1.65f)
            };
            _edges = ReverberationOverlap.BuildEdges(_shape, out _reach, out _aimOffset);
            var previewShape = _shape;
            previewShape.origin = -new Vector2(_aimOffset.x, _aimOffset.z);
            var natural = _footprint switch
            {
                Footprint.GuitarDefensive => ReverberationGlyph.Encore,
                Footprint.GuitarSpecial or Footprint.TromboneSpecial => ReverberationGlyph.Reprise,
                Footprint.FluteSpecial => ReverberationGlyph.Burst,
                Footprint.CymbalsParry => ReverberationGlyph.Amp,
                _ => (ReverberationGlyph?)null
            };
            _naturalLabel.text = natural.HasValue ? $"Natural REV: {natural}. Other types are stress tests."
                : "Generic comparison footprint";

            float halfWidth = 0f, halfHeight = 0f;
            foreach (var edge in _edges)
            {
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(edge - _aimOffset, previewCamera.transform.right)));
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(Vector3.Dot(edge - _aimOffset, previewCamera.transform.up)));
            }
            float xBudget = _selected < 0 ? .26f : .83f;
            float yBudget = _selected < 0 ? .27f : .60f;
            previewCamera.orthographicSize = Mathf.Max(_baseSize,
                Mathf.Max((halfWidth + .5f) / (_aspect * xBudget), (halfHeight + .5f) / yBudget));

            var ground = new Plane(Vector3.up, Vector3.zero);
            for (int i = 0; i < _samples.Length; ++i)
            {
                var sample = _samples[i];
                bool visible = _selected < 0 || i == _selected;
                sample.Field.gameObject.SetActive(visible);
                sample.Label.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;

                int colourIndex = _footprint switch
                {
                    Footprint.GuitarDefensive or Footprint.GuitarSpecial => 0,
                    Footprint.CymbalsParry => 1,
                    Footprint.TromboneSpecial => 2,
                    Footprint.FluteSpecial => 3,
                    _ => i
                };
                sample.Tint = palette[colourIndex].Tint;
                sample.Field.ConfigureGameplayAppearance(sample.Tint, Color.Lerp(Color.black, sample.Tint, .35f),
                    previewCamera, default, float.PositiveInfinity, preserveFieldHue: _footprint == Footprint.TromboneSpecial);
                sample.Field.SetShape(previewShape);
                sample.Origin.localPosition = -_aimOffset;
                sample.Body.Present(sample.Tint, 1f, _shape.outerRadius * 2f);

                var position = _selected < 0 ? Positions[i] : new Vector2(.5f, .43f);
                sample.Label.style.left = Length.Percent((position.x - .1f) * 100f);
                sample.Label.style.top = Length.Percent((1f - position.y - (_selected < 0 ? .15f : .31f)) * 100f);
                sample.Label.style.color = sample.Tint;
                var ray = previewCamera.ViewportPointToRay(new Vector3(position.x, position.y));
                if (ground.Raycast(ray, out var distance)) sample.Field.transform.position = ray.GetPoint(distance);
            }
            _built = false;
        }

        private void BuildPlayback()
        {
            var right = previewCamera.transform.right;
            right.y = 0f;
            right.Normalize();
            var forward = Vector3.Cross(right, Vector3.up);
            _incomingDirection = _incoming switch { 1 => -right, 2 => forward, 3 => -forward, _ => right };
            for (int i = 0; i < _samples.Length; ++i)
            {
                var sample = _samples[i];
                sample.StopEffects();
                if (_selected >= 0 && i != _selected || !_armed) continue;
                var centre = sample.Field.transform.position;
                var contact = centre + ContactOffset();
                contact.y = visuals.rendering.groundHeight;
                var direction = _incomingDirection;
                float radius = _shape.outerRadius;
                var glyph = Glyphs[i];
                (sample.Contact, sample.Release, sample.Motes) = ResonanceActivationVisual.PlayActivation(
                    visuals, glyph, _shape, _edges, _reach, sample.Origin.position, centre, direction, contact,
                    palette[_incomingColour].Tint, sample.Tint);
                var replayOrigin = _footprint == Footprint.TromboneSpecial
                    ? sample.Origin.position - new Vector3(_shape.direction.x, 0f, _shape.direction.y) * _shape.halfLength
                    : centre;
                replayOrigin.y = visuals.rendering.groundHeight;
                if (glyph is ReverberationGlyph.Reprise or ReverberationGlyph.Encore)
                    sample.Reconstruction = ResonanceActivationVisual.Reconstruct(visuals, replayOrigin, direction, radius, sample.Tint, glyph == ReverberationGlyph.Reprise);
                sample.Reaction = glyph switch
                {
                    ReverberationGlyph.Amp or ReverberationGlyph.Encore =>
                        ResonanceActivationVisual.PlayArea(visuals, centre, direction, radius, glyph == ReverberationGlyph.Amp),
                    ReverberationGlyph.Reprise => ReplayAccent(centre, direction, sample.Tint),
                    ReverberationGlyph.Sustain => ResonanceActivationVisual.StandingWave(sample.Origin.position, visuals,
                        _shape, _edges, _reach, SustainDuration, empowered: false),
                    _ => null
                };
            }
            _built = true;
        }

        private ResonanceActivationVisual ReplayAccent(Vector3 centre, Vector3 direction, Color tint)
        {
            if (_footprint != Footprint.TromboneSpecial)
                return ResonanceActivationVisual.PlayArea(visuals, centre, direction, _shape.outerRadius,
                    amplification: false, reprise: true);

            var beamDirection = new Vector3(_shape.direction.x, 0f, _shape.direction.y);
            var beam = trombone.special;
            return ResonanceActivationVisual.PlayLaser(visuals,
                centre - beamDirection * _shape.halfLength + Vector3.up * visuals.rendering.groundHeight,
                beamDirection, _shape.halfLength * 2f, beam.beamWidth, beam.beamVisualDuration, tint);
        }

        private Vector3 ContactOffset()
        {
            if (_centreContact || _edges.Length < 4) return Vector3.zero;
            var ray = -_incomingDirection;
            float farthest = 0f;
            for (int i = 0; i < _edges.Length - 2; i += 2)
            {
                CheckEdge(_edges[i], _edges[i + 2]);
                CheckEdge(_edges[i + 1], _edges[i + 3]);
            }
            CheckEdge(_edges[0], _edges[1]);
            CheckEdge(_edges[^2], _edges[^1]);
            return ray * farthest;

            void CheckEdge(Vector3 a, Vector3 b)
            {
                var edge = b - a;
                float det = Cross(ray, edge);
                if (Mathf.Abs(det) < .00001f) return;
                var start = a - _aimOffset;
                float across = Cross(start, ray) / det;
                if (across >= 0f && across <= 1f)
                    farthest = Mathf.Max(farthest, Cross(start, edge) / det);
            }

            static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;
        }

        private void Update()
        {
            if (!Mathf.Approximately(_aspect, previewCamera.aspect)) Layout();
            if (_playing)
            {
                _time += Time.unscaledDeltaTime * _speed;
                if (_loop) _time = Mathf.Repeat(_time, TimelineDuration);
                else if (_time >= TimelineDuration) { _time = TimelineDuration; _playing = false; }
            }

            if (!_built) BuildPlayback();
            float fieldTime = _armed ? 1f + _time : Time.unscaledTime;
            foreach (var sample in _samples)
            {
                if (!sample.Field.gameObject.activeSelf) continue;
                sample.Body.FootprintMotionOverride = _sparks;
                sample.Body.SamplePreview(fieldTime, _armed ? _time : -1f, _showField, _footprint == Footprint.TromboneSpecial, _reach);
                sample.Contact?.Sample(_time, _showContact);
                sample.Motes?.Sample(_time, _showMotes);
                sample.Reconstruction?.Sample(_time, _showReaction);
                sample.Release?.Sample(_time, _showRelease);
                sample.Reaction?.Sample(_time, _showReaction);
            }
            _timeline.SetValueWithoutNotify(_time);
            _clock.text = $"{_time:0.00} s";
            _play.text = _playing ? "Pause" : "Play";
        }

        private void TogglePlayback()
        {
            if (!_armed || _time >= TimelineDuration) Seek(0f);
            _playing = !_playing;
        }

        private void Step(float delta)
        {
            _playing = false;
            Seek(_time + delta);
        }

        private void Seek(float time)
        {
            if (!_armed) _built = false;
            _armed = true;
            _time = Mathf.Clamp(time, 0f, TimelineDuration);
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        private static Button AddButton(VisualElement parent, string label, Action action)
        {
            var button = new Button(action) { text = label };
            parent.Add(button);
            return button;
        }

        private static void Dropdown(VisualElement parent, string[] choices, int index, Action<int> change)
        {
            var dropdown = new DropdownField(new List<string>(choices), index);
            dropdown.RegisterValueChangedCallback(_ => change(dropdown.index));
            parent.Add(dropdown);
        }

        private static void Toggle(VisualElement parent, string label, bool value, Action<bool> change)
        {
            var toggle = new Toggle(label) { value = value };
            toggle.RegisterValueChangedCallback(evt => change(evt.newValue));
            parent.Add(toggle);
        }

        private void OnDisable()
        {
            _view?.RemoveFromHierarchy();
            if (_baseSize > 0f && previewCamera) previewCamera.orthographicSize = _baseSize;
            foreach (var sample in _samples)
            {
                if (sample == null) continue;
                sample.StopEffects();
                if (sample.Field) Destroy(sample.Field.gameObject);
            }
            Array.Clear(_samples, 0, _samples.Length);
        }
    }
}
