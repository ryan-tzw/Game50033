namespace Game50033
{
    using System.Collections.Generic;
    using Examples;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;
    using Pattern = RevActivationParticles.Pattern;

    // Shared renderer for the approved activation sequence, attack accents and activated Sustain.
    [DefaultExecutionOrder(1100)]
    internal sealed class ResonanceActivationVisual : MonoBehaviour
    {
        private enum Study { Trail = 0, Contact = 1, Burst = 3, Standing = 4, Beacon = 9, Particles = 10, Ignition = 11 }

        private static readonly Stack<ResonanceActivationVisual> Pool = new();
        private static readonly Dictionary<Shader, Material> Materials = new();
        private static GameManager _sceneFlow;
        private static Scene _flowScene;

        private MeshRenderer _renderer;
        private MeshFilter _filter;
        private MaterialPropertyBlock _block;
        private ResonanceUnifiedTuning _tuning;
        private GameManager _flow;
        private Study _study;
        private bool _leased;
        private bool _manual, _visualPaused;
        private ResonanceUnifiedTuning.ActivationSettings _revision;
        private Mesh _particleMesh;
        private RevActivationParticles _particles;
        private Pattern _pattern;
        private ResonanceActivationVisual _cinders;
        private float _emissionEnd;
        private float _standingEnd;
        private ResonatingAttack _liveAttack;
        private Vector3 _origin, _direction, _burstCentre;
        private float _size, _width, _delay, _duration, _age, _intensity, _tickAt;
        private ReverberationFieldShape _shape;
        private Color _tint, _sourceTint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Pool.Clear();
            foreach (var material in Materials.Values)
                if (material) Destroy(material);
            Materials.Clear();
            _sceneFlow = null;
            _flowScene = default;
        }

        internal static bool IsAvailable(ResonanceVisualTuning visuals) =>
            visuals != null && visuals.unified != null && visuals.unified.activationShader != null;

        private static ResonanceActivationVisual Rent(ResonanceVisualTuning visuals, Study study, Transform parent = null)
        {
            if (!IsAvailable(visuals)) return null;
            ResonanceActivationVisual effect = null;
            while (Pool.Count > 0 && !effect) effect = Pool.Pop();
            if (!effect)
            {
                var root = new GameObject("Procedural RES/REV");
                effect = root.AddComponent<ResonanceActivationVisual>();
                effect._filter = root.AddComponent<MeshFilter>();
                effect._renderer = root.AddComponent<MeshRenderer>();
                effect._renderer.shadowCastingMode = ShadowCastingMode.Off;
                effect._renderer.receiveShadows = false;
                effect._block = new MaterialPropertyBlock();
            }

            var tuning = visuals.unified;
            if (!Materials.TryGetValue(tuning.activationShader, out var material) || !material)
            {
                material = new Material(tuning.activationShader) { hideFlags = HideFlags.HideAndDontSave };
                Materials[tuning.activationShader] = material;
            }
            effect.transform.SetParent(parent, false);
            var scene = parent ? parent.gameObject.scene : SceneManager.GetActiveScene();
            if (!parent && effect.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(effect.gameObject, scene);
            effect.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            effect.transform.localScale = Vector3.one;
            effect.gameObject.layer = visuals.Layer;
            effect._filter.sharedMesh = tuning.fillMesh;
            effect._renderer.sharedMaterial = material;
            effect._renderer.sortingOrder = visuals.rendering.sortingOrder + 3;
            effect._renderer.enabled = false;
            effect._study = study;
            effect._tuning = tuning;
            effect._cinders = null;
            effect._emissionEnd = effect._standingEnd = float.PositiveInfinity;
            effect._age = effect._delay = 0f;
            effect._width = 0f;
            effect._duration = float.PositiveInfinity;
            effect._intensity = 1f;
            effect._sourceTint = visuals.colors.activation;
            effect._tickAt = float.NegativeInfinity;
            effect._liveAttack = null;
            effect._manual = effect._visualPaused = false;
            effect._revision = null;
            effect._leased = true;
            effect.gameObject.SetActive(true);
            return effect;
        }

        internal static ResonanceActivationVisual CreateTrail(Transform parent, ResonanceVisualTuning visuals)
        {
            var trail = Rent(visuals, Study.Trail, parent);
            if (trail && visuals.unified.useRevisedActivation) trail._revision = visuals.unified.revisedActivation;
            return trail;
        }

        internal void DrawTrail(Vector3 head, Vector3 direction, Color hue, float clock)
        {
            _age = clock;
            _size = _tuning.trailLength;
            _width = _tuning.trailWidth;
            _tint = hue;
            SetBillboard(head - direction.normalized * (_size * .35f), _size * 1.7f, _width * 2.8f, direction, true);
            Draw(head, direction);
        }

        internal void Hide() => _renderer.enabled = false;

        internal void SetStandingVisible(bool visible)
        {
            if (!_leased) return;
            _visualPaused = !visible;
            if (!visible) Hide();
            if (_cinders)
            {
                _cinders._visualPaused = !visible;
                if (!visible) _cinders.Hide();
            }
        }

        internal static void PlayActivation(in ResonanceActivation activation)
        {
            var visuals = activation.Effect.Visuals;
            var tint = activation.Creator.CharacterTint;
            PlayActivation(visuals, activation.Effect.Glyph, activation.Footprint, activation.VisualEdges,
                activation.VisualReach, activation.GroundOrigin, activation.GroundAimPoint, activation.AttackDirection,
                activation.VisualContact, activation.Resonator.CharacterTint, tint);
        }

        internal static (ResonanceActivationVisual Contact, ResonanceActivationVisual Release,
            ResonanceActivationVisual Motes) PlayActivation(ResonanceVisualTuning visuals, ReverberationGlyph glyph,
            ReverberationFieldShape shape, Vector3[] edges, float reach, Vector3 groundOrigin, Vector3 groundAimPoint,
            Vector3 direction, Vector3 contact, Color incomingTint, Color fieldTint)
        {
            if (!IsAvailable(visuals)) return default;
            var t = visuals.unified;
            var identity = t.revIdentity;
            var centre = groundAimPoint;
            centre.y = visuals.rendering.groundHeight;
            groundOrigin.y = centre.y;
            var spark = Play(visuals, Study.Contact, contact, direction, t.contactDuration, t.impactSize * .62f, incomingTint);
            ResonanceActivationVisual release = null;
            if (glyph == ReverberationGlyph.Amp)
                release = Play(visuals, Study.Beacon, centre, direction, .34f, reach, fieldTint);
            else if (glyph == ReverberationGlyph.Burst)
            {
                release = Play(visuals, Study.Burst, groundOrigin, ShapeDirection(shape),
                    identity.burstRelease, reach, fieldTint, identity.burstCharge);
                release._shape = shape;
                release._burstCentre = centre;
            }

            var pattern = glyph switch
            {
                ReverberationGlyph.Amp => Pattern.Amp,
                ReverberationGlyph.Burst => Pattern.Burst,
                ReverberationGlyph.Encore => Pattern.Encore,
                ReverberationGlyph.Reprise => Pattern.Reprise,
                _ => Pattern.Conversion
            };
            float delay = glyph == ReverberationGlyph.Burst ? identity.burstCharge : 0f;
            var motes = PlayMotes(visuals, pattern, centre, direction, reach, fieldTint, edges, groundOrigin - centre,
                .94f + identity.encoreDelay, delay, shape);
            return (spark, release, motes);
        }

        internal static ResonanceActivationVisual Reconstruct(ResonanceVisualTuning visuals, Vector3 origin,
            Vector3 direction, float radius, Color tint, bool reprise)
        {
            if (!IsAvailable(visuals)) return null;
            return PlayMotes(visuals, reprise ? Pattern.Recall : Pattern.Reconstruction, origin, direction,
                Mathf.Clamp(radius, .22f, 1.5f), tint, null, Vector3.zero, reprise ? .34f : .24f);
        }

        private static ResonanceActivationVisual PlayMotes(ResonanceVisualTuning visuals, Pattern pattern, Vector3 origin,
            Vector3 direction, float reach, Color tint, Vector3[] edges, Vector3 offset, float duration, float delay = 0f,
            ReverberationFieldShape footprint = default)
        {
            var effect = Play(visuals, Study.Particles, origin, direction, duration, reach, tint, delay);
            if (!effect._particleMesh)
            {
                effect._particleMesh = new Mesh { name = "REV activation motes" };
                effect._particleMesh.MarkDynamic();
                effect._particles = new RevActivationParticles();
            }
            effect._filter.sharedMesh = effect._particleMesh;
            effect._pattern = pattern;
            effect._sourceTint = visuals.sustain.fieldColor;
            effect._particles.Configure(pattern, edges, offset, reach, visuals.unified.revIdentity, effect.GetInstanceID(), footprint);
            return effect;
        }

        private static Vector3 ShapeDirection(ReverberationFieldShape shape)
        {
            var direction = new Vector3(shape.direction.x, 0f, shape.direction.y);
            return direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
        }

        internal static ResonanceActivationVisual Ignite(ResonanceVisualTuning visuals, Vector3 origin,
            Vector3 direction, float radius, ResonatingAttack attack = null)
        {
            if (!IsAvailable(visuals)) return null;
            var effect = Play(visuals, Study.Ignition, origin, direction, .18f,
                Mathf.Clamp(radius, .16f, .72f), visuals.colors.activation);
            effect._liveAttack = attack;
            return effect;
        }

        internal static ResonanceActivationVisual StandingWave(Vector3 origin, ResonanceVisualTuning visuals,
            ReverberationFieldShape shape, Vector3[] edges, float reach, float duration, bool empowered, Color revTint)
        {
            if (!IsAvailable(visuals) || edges.Length < 4) return null;
            var identity = visuals.unified.revIdentity;
            // Lift the overlay towards the camera along its sight line so it registers with the old field sheets.
            var camera = Camera.main;
            var view = camera ? camera.transform.forward : Vector3.down;
            float height = visuals.rendering.groundHeight;
            origin += Mathf.Abs(view.y) > .001f ? view * (height / view.y) : Vector3.up * height;
            var direction = ShapeDirection(shape);
            var effect = Play(visuals, Study.Standing, origin, direction, duration + identity.sustainFade, reach,
                visuals.sustain.fieldColor);
            effect._shape = shape;
            effect._standingEnd = duration;
            effect._sourceTint = revTint;
            effect._intensity = empowered ? effect._tuning.empoweredStandingIntensity : 1f;
            effect._cinders = PlayMotes(visuals, Pattern.Cinders, origin, direction, reach, visuals.sustain.fieldColor,
                edges, Vector3.zero, duration + Mathf.Max(1.18f, identity.sustainFade + .01f));
            effect._cinders._emissionEnd = duration;
            return effect;
        }

        internal void PulseTick()
        {
            if (_leased && _age < _standingEnd) _tickAt = _age;
        }

        internal void FinishStanding(bool naturalExpiry)
        {
            if (!_leased) return;
            if (naturalExpiry && !_visualPaused)
            {
                _age = Mathf.Max(_standingEnd, _age);
                if (_cinders) _cinders._age = Mathf.Max(_standingEnd, _cinders._age);
                // The particle tail owns its remaining lifetime from here.
                _cinders = null;
            }
            else Release();
        }

        private static ResonanceActivationVisual Play(ResonanceVisualTuning visuals, Study study, Vector3 origin,
            Vector3 direction, float duration, float size, Color tint, float delay = 0f)
        {
            var effect = Rent(visuals, study);
            effect._origin = origin;
            effect.transform.position = origin;
            effect._direction = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            effect._duration = duration;
            effect._delay = delay;
            effect._size = Mathf.Max(.02f, size);
            effect._tint = tint;
            var scene = effect.gameObject.scene;
            if (_flowScene != scene)
            {
                _flowScene = scene;
                _sceneFlow = FindFirstObjectByType<GameManager>();
            }
            effect._flow = _sceneFlow;
            if (effect._flow) effect._flow.EncounterReset += effect.Release;
            return effect;
        }

        private void LateUpdate()
        {
            if (!_leased || _manual || _visualPaused || _study == Study.Trail) return;
            _age += Time.deltaTime;
            RenderAtAge();
        }

        internal void Sample(float age, bool visible)
        {
            _manual = true;
            _age = age;
            if (_cinders) _cinders.Sample(age, visible);

            if (!visible || age < _delay || age >= _delay + _duration)
            {
                Hide();
                return;
            }
            if (_study == Study.Standing)
            {
                float firstTick = _tuning.revIdentity.sustainConversion + .72f;
                _tickAt = age < firstTick ? float.NegativeInfinity : firstTick + Mathf.Floor((age - firstTick) / .72f) * .72f;
            }
            RenderAtAge();
        }

        private void RenderAtAge()
        {
            if (_age < _delay) return;
            float age = _age - _delay;
            if (age >= _duration || (_liveAttack && !_liveAttack.isActiveAndEnabled))
            {
                Release();
                return;
            }
            if (_study == Study.Particles)
            {
                var camera = Camera.main;
                var rotation = camera ? camera.transform.rotation : Quaternion.Euler(43f, 0f, 0f);
                _particles.Draw(_particleMesh, _pattern, age, _emissionEnd, _direction, _size, _tint, _sourceTint,
                    _tuning.revIdentity, rotation * Vector3.right, rotation * Vector3.up);
                if (_particleMesh.vertexCount > 0) Draw(_origin, _direction);
                else Hide();
                return;
            }
            if (_study == Study.Standing)
            {
                SetGround(_origin, _size * (2.3f + _tuning.revIdentity.sustainPulseReach * 2f));
                Draw(_origin, _direction);
                return;
            }
            if (_study == Study.Beacon)
            {
                float height = _size * _tuning.revIdentity.ampBeaconHeight;
                SetBillboard(_origin + Vector3.up * (height * .46f), _size * 1.8f, height * 1.45f + _size * .3f, _direction, false);
                Draw(_origin, _direction);
                return;
            }
            if (_study == Study.Burst)
            {
                // Allow for the 1.5x wavefront, its serration and the Gaussian halo in stretched footprint space.
                float stretch = Mathf.Max(1f, _shape.stretchFactor);
                SetGround(_burstCentre, _size * (3f + 1.75f * stretch));
            }
            else if (_study == Study.Ignition)
            {
                if (_liveAttack && _liveAttack.HitVolume) _origin = _liveAttack.HitVolume.bounds.center;
                SetBillboard(_origin, _size * 2.2f, _size * 1.65f, _direction, true);
            }
            else
            {
                var camera = Camera.main;
                var towardCamera = camera ? -camera.transform.forward : Vector3.up;
                SetBillboard(_origin + towardCamera * .08f, _size * 1.8f, _size * 1.4f, _direction, false);
            }
            Draw(_origin, _direction);
        }

        private void SetGround(Vector3 centre, float size)
        {
            transform.SetPositionAndRotation(centre, Quaternion.Euler(90f, 0f, 0f));
            transform.localScale = new Vector3(size, size, 1f);
        }

        private void SetBillboard(Vector3 centre, float width, float height, Vector3 direction, bool align)
        {
            var camera = Camera.main;
            var rotation = camera ? camera.transform.rotation : Quaternion.Euler(43f, 0f, 0f);
            if (align)
            {
                var local = Quaternion.Inverse(rotation) * direction;
                rotation *= Quaternion.Euler(0f, 0f, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg);
            }
            transform.SetPositionAndRotation(centre, rotation);
            var inherited = transform.parent ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(width / Mathf.Max(.001f, Mathf.Abs(inherited.x)),
                height / Mathf.Max(.001f, Mathf.Abs(inherited.y)), 1f);
        }

        private void Draw(Vector3 origin, Vector3 direction)
        {
            _block.Clear();
            _block.SetColor("_Tint", _tint);
            _block.SetColor("_SourceTint", _sourceTint);
            _block.SetColor("_Hot", _tuning.whiteGold);
            _block.SetVector("_Origin", origin);
            _block.SetVector("_Forward", direction);
            _block.SetVector("_TimeAndMode", new Vector4(_age - _delay, Mathf.Min(3600f, _duration), (int)_study, 0f));
            _block.SetVector("_Dimensions", new Vector4(_size, _width, _intensity * _tuning.activationIntensity, Mathf.Min(60f, _age - _tickAt)));
            if (_revision != null)
                _block.SetVector("_RevisedContact", new Vector4(_revision.contactIntensity, _revision.strandThickness,
                    _revision.strandTurbulence, 1f));
            var identity = _tuning.revIdentity;
            _block.SetVector("_SustainTiming", new Vector4(identity.sustainConversion, identity.sustainPulseTime,
                identity.sustainPulseReach, identity.sustainFlashTime));
            _block.SetVector("_Identity", new Vector4(identity.ampContraction, identity.ampBeaconHeight,
                _standingEnd, identity.moteIntensity));
            _block.SetVector("_FieldCentre", _burstCentre);
            if (_study is Study.Standing or Study.Burst)
            {
                _block.SetVector("_Footprint", new Vector4((int)_shape.kind, _shape.innerRadius,
                    _shape.outerRadius, _shape.halfLength));
                _block.SetVector("_Stretch", new Vector4(_shape.stretchAxis.x, _shape.stretchAxis.y,
                    Mathf.Max(1f, _shape.stretchFactor), _shape.sweepAngle));
            }
            _renderer.SetPropertyBlock(_block);
            _renderer.enabled = true;
        }

        internal void Stop() => Release();

        internal bool Follows(ResonatingAttack attack) => _leased && _liveAttack == attack;

        private void Release()
        {
            if (!_leased) return;
            _leased = false;
            if (_flow) _flow.EncounterReset -= Release;
            _flow = null;
            if (_cinders)
            {
                _cinders.Release();
                _cinders = null;
            }
            Hide();
            if (Pool.Count >= 24)
            {
                Destroy(gameObject);
                return;
            }
            transform.SetParent(null, false);
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void OnDestroy()
        {
            if (_flow) _flow.EncounterReset -= Release;
            if (_particleMesh) Destroy(_particleMesh);
        }
    }
}
