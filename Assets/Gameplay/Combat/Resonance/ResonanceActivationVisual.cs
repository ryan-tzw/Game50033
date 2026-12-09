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
        private enum Study { Trail, Contact, Release, Burst, Standing, Crosswind, Shred, Echo, Laser, Beacon, Particles }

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
        private bool _leased, _unscaled;
        private bool _manual, _visualPaused;
        private ResonanceUnifiedTuning.ActivationSettings _revision;
        private Mesh _particleMesh;
        private RevActivationParticles _particles;
        private Pattern _pattern;
        private ResonanceActivationVisual _cinders;
        private float _emissionEnd;
        private float _standingEnd;
        private Transform _carrier;
        private SpriteRenderer _carrierSprite;
        private MeshRenderer _carrierMesh;
        private LineRenderer _carrierLine;
        private ResonatingAttack _liveAttack;
        private bool _followsCarrier;
        private Vector3 _origin, _direction, _previous;
        private Vector3 _triangleLeft, _triangleRight;
        private float _size, _width, _delay, _duration, _age, _intensity, _tickAt, _kind;
        private float _nextSample;
        private readonly Vector3[] _ghosts = new Vector3[3];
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
            effect._age = effect._delay = effect._kind = effect._nextSample = 0f;
            effect._width = 0f;
            effect._duration = float.PositiveInfinity;
            effect._intensity = 1f;
            effect._sourceTint = visuals.colors.activation;
            effect._tickAt = float.NegativeInfinity;
            effect._carrier = null;
            effect._liveAttack = null;
            effect._carrierSprite = null;
            effect._carrierMesh = null;
            effect._carrierLine = null;
            effect._followsCarrier = false;
            effect._unscaled = true;
            effect._manual = effect._visualPaused = false;
            effect._revision = null;
            effect._triangleLeft = effect._triangleRight = Vector3.zero;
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

        internal void DrawTrail(Vector3 head, Vector3 direction, Color hue, float clock, float transfer = 0f, float opacity = 1f)
        {
            _age = clock;
            _size = Mathf.Lerp(_tuning.trailLength, _tuning.trailLength * .65f, transfer);
            _width = _tuning.trailWidth;
            _kind = transfer;
            _intensity = opacity;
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
            if (glyph == ReverberationGlyph.Amp) fieldTint = visuals.colors.activation;
            var spark = Play(visuals, Study.Contact, contact, direction, t.contactDuration, t.impactSize * .62f, incomingTint);
            ResonanceActivationVisual release = null;
            if (glyph == ReverberationGlyph.Amp)
                release = Play(visuals, Study.Beacon, centre, direction, .34f, reach, fieldTint);
            else if (glyph == ReverberationGlyph.Burst)
            {
                release = Play(visuals, Study.Burst, groundOrigin, ShapeDirection(shape),
                    identity.burstRelease, reach, fieldTint, identity.burstCharge);
                release._shape = shape;
                release._previous = centre;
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
                .94f + identity.encoreDelay, delay);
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
            Vector3 direction, float reach, Color tint, Vector3[] edges, Vector3 offset, float duration, float delay = 0f)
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
            effect._particles.Configure(pattern, edges, offset, reach, visuals.unified.revIdentity, effect.GetInstanceID());
            return effect;
        }

        private static Vector3 ShapeDirection(ReverberationFieldShape shape)
        {
            var direction = new Vector3(shape.direction.x, 0f, shape.direction.y);
            return direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
        }

        internal static ResonanceActivationVisual PlayArea(ResonanceVisualTuning visuals, Vector3 origin, Vector3 direction, float radius,
            bool amplification, bool reprise = false, Vector3? left = null, Vector3? right = null)
        {
            if (!IsAvailable(visuals)) return null;
            origin.y = visuals.rendering.groundHeight;
            var effect = Play(visuals, amplification ? Study.Shred : Study.Echo, origin, direction,
                visuals.unified.areaAccentDuration, radius, visuals.colors.activation);
            if (left.HasValue && right.HasValue)
            {
                effect._triangleLeft = left.Value - origin;
                effect._triangleRight = right.Value - origin;
                effect._kind = 1f;
            }
            if (reprise) effect._kind += 2f;
            return effect;
        }

        internal static ResonanceActivationVisual PlayLaser(ResonanceVisualTuning visuals, Vector3 origin, Vector3 direction, float length,
            float width, float duration, Color sourceTint)
        {
            if (!IsAvailable(visuals)) return null;
            var effect = Play(visuals, Study.Laser, origin, direction, duration, length, visuals.colors.activation);
            effect._width = width;
            effect._sourceTint = sourceTint;
            return effect;
        }

        internal static ResonanceActivationVisual FollowProjectile(ResonanceVisualTuning visuals, Transform carrier,
            Vector3 direction, float width, bool amplification, bool reprise = false, ResonatingAttack attack = null)
        {
            if (!IsAvailable(visuals)) return null;
            var effect = Play(visuals, amplification ? Study.Crosswind : Study.Echo, carrier.position, direction,
                float.PositiveInfinity, visuals.unified.trailLength, visuals.colors.activation);
            effect._followsCarrier = true;
            effect._carrier = carrier;
            effect._liveAttack = attack;
            effect._unscaled = false;
            effect._width = width;
            effect._kind = reprise ? 3f : 2f;
            if (!amplification)
            {
                var sprite = carrier.GetComponentInChildren<SpriteRenderer>();
                var mesh = carrier.GetComponentInChildren<MeshRenderer>();
                if (sprite && sprite.enabled) effect._carrierSprite = sprite;
                else if (mesh && mesh.enabled) effect._carrierMesh = mesh;
                else effect._carrierLine = carrier.GetComponentInChildren<LineRenderer>();
            }
            for (int i = 0; i < effect._ghosts.Length; i++) effect._ghosts[i] = carrier.position;
            return effect;
        }

        internal static ResonanceActivationVisual StandingWave(Vector3 origin, ResonanceVisualTuning visuals,
            ReverberationFieldShape shape, Vector3[] edges, float reach, float duration, bool empowered)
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
            effect._intensity = empowered ? effect._tuning.empoweredStandingIntensity : 1f;
            effect._cinders = PlayMotes(visuals, Pattern.Cinders, origin, direction, reach, visuals.sustain.fieldColor,
                edges, Vector3.zero, duration + Mathf.Max(.8f, identity.sustainFade + .01f));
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
            if (study is Study.Standing or Study.Particles or Study.Beacon or Study.Burst or Study.Contact)
                effect._unscaled = false;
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
            if (!_leased || _manual || _visualPaused || _study == Study.Trail && float.IsPositiveInfinity(_duration)) return;
            _age += _unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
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
                float firstTick = _tuning.revIdentity.sustainConversion + .20f;
                _tickAt = age < firstTick ? float.NegativeInfinity : firstTick + Mathf.Floor((age - firstTick) / .72f) * .72f;
            }
            RenderAtAge();
        }

        private void RenderAtAge()
        {
            if (_age < _delay) return;
            float age = _age - _delay;
            if (age >= _duration || _followsCarrier && (!_carrier || !_carrier.gameObject.activeInHierarchy
                || _liveAttack && !_liveAttack.IsReady || _carrierSprite && !_carrierSprite.enabled
                || _carrierMesh && !_carrierMesh.enabled || _carrierLine && !_carrierLine.enabled))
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
            if (_study == Study.Trail)
            {
                float progress = age / _duration;
                float elapsed = _age;
                DrawTrail(Vector3.Lerp(_origin, _previous, progress), _direction, _tint,
                    _manual || _revision != null ? age : Time.unscaledTime,
                    progress, 1f - Mathf.SmoothStep(0f, 1f, progress));
                _age = elapsed;
                return;
            }
            if (_followsCarrier)
            {
                var position = _carrier.position;
                if (age >= _nextSample)
                {
                    for (int i = _ghosts.Length - 1; i > 0; i--) _ghosts[i] = _ghosts[i - 1];
                    _ghosts[0] = _origin;
                    _nextSample = age + _tuning.replayGhostInterval;
                }
                var motion = position - _origin;
                if (motion.sqrMagnitude > .000001f) _direction = motion.normalized;
                _origin = position;
                var span = Mathf.Max(_size, Vector3.Distance(_origin, _ghosts[^1]));
                if (_carrierLine && _carrierLine.positionCount >= 2)
                    span += Vector3.Distance(_carrierLine.GetPosition(0), _carrierLine.GetPosition(1));
                SetBillboard(_origin - _direction * (span * .5f), span * 2f + _width,
                    Mathf.Max(_width * 3.5f, span * .75f), _direction, true);
            }
            else if (_study == Study.Burst)
                SetGround(_origin, _size * 3.7f);
            else if (_study == Study.Shred || _study == Study.Echo)
                SetGround(_origin, _size * 4f);
            else if (_study == Study.Laser)
                SetBillboard(_origin + _direction * (_size * .5f), _size * 1.1f, _width * 2.4f, _direction, true);
            else
            {
                var camera = Camera.main;
                var towardCamera = camera ? -camera.transform.forward : Vector3.up;
                var lift = _study == Study.Release ? Vector3.up * (_size * .18f) : towardCamera * .08f;
                if (_revision != null && _study == Study.Release)
                    SetBillboard(_origin + Vector3.up * (_size * _revision.eruptionHeight * .5f),
                        _size * (_revision.radialSpread * 2.5f + .5f),
                        _size * (_revision.eruptionHeight * 2f + 1f), _direction, false);
                else
                    SetBillboard(_origin + lift, _size * 1.8f, _size * 1.4f, _direction, false);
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
            _block.SetVector("_EchoUV", Vector4.zero);
            _block.SetVector("_EchoOffset", Vector4.zero);
            _block.SetVector("_EchoSize", Vector4.zero);
            _block.SetFloat("_Projectile", _followsCarrier ? 1f : 0f);
            _block.SetColor("_Tint", _tint);
            _block.SetColor("_SourceTint", _sourceTint);
            _block.SetColor("_Hot", _tuning.whiteGold);
            _block.SetVector("_Origin", origin);
            _block.SetVector("_Forward", direction);
            _block.SetVector("_TimeAndMode", new Vector4(_age - _delay, Mathf.Min(3600f, _duration), (int)_study, _kind));
            _block.SetVector("_Dimensions", new Vector4(_size, _width, _intensity * _tuning.activationIntensity, Mathf.Min(60f, _age - _tickAt)));
            _block.SetVector("_RevisedContact", Vector4.zero);
            if (_revision != null)
            {
                var r = _revision;
                _block.SetVector("_RevisedContact", new Vector4(r.contactIntensity, r.strandThickness, r.strandTurbulence, 1f));
                _block.SetVector("_Ribbons", new Vector4(r.ribbonCount, r.ribbonThickness, r.ribbonCurvature, r.eruptionHeight));
                _block.SetVector("_Energy", new Vector4(r.radialSpread, r.density, r.emission, r.coreBrightness));
                _block.SetVector("_DischargeDetail", new Vector4(r.saturation, r.whiteCore, r.groundDischarge, r.fragmentDensity));
                _block.SetFloat("_FragmentLifetime", r.fragmentLifetime);
            }
            _block.SetVector("_Left", _triangleLeft);
            _block.SetVector("_Right", _triangleRight);
            if (_followsCarrier)
            {
                _block.SetVector("_GhostOne", _ghosts[0]);
                _block.SetVector("_GhostTwo", _ghosts[1]);
                _block.SetVector("_GhostThree", _ghosts[2]);
                if (_carrierSprite && _carrierSprite.sprite)
                {
                    var sprite = _carrierSprite.sprite;
                    var rect = sprite.rect;
                    var texture = sprite.texture;
                    var scale = _carrierSprite.transform.lossyScale;
                    _block.SetTexture("_EchoSprite", texture);
                    _block.SetVector("_EchoUV", new Vector4(rect.x / texture.width, rect.y / texture.height,
                        rect.width / texture.width, rect.height / texture.height));
                    _block.SetVector("_EchoSize", new Vector4(sprite.bounds.size.x * Mathf.Abs(scale.x),
                        sprite.bounds.size.y * Mathf.Abs(scale.y), _carrierSprite.flipX ? -1f : 1f,
                        _carrierSprite.flipY ? -1f : 1f));
                    _block.SetVector("_EchoOffset", _carrierSprite.bounds.center - origin);
                }
                else if (_carrierMesh)
                {
                    var right = Camera.main ? Camera.main.transform.right : Vector3.right;
                    var up = Camera.main ? Camera.main.transform.up : Vector3.up;
                    var scale = _carrierMesh.transform.localToWorldMatrix;
                    var x = scale.MultiplyVector(Vector3.right);
                    var y = scale.MultiplyVector(Vector3.up);
                    var z = scale.MultiplyVector(Vector3.forward);
                    float Width(Vector3 axis) => new Vector3(Vector3.Dot(x, axis),
                        Vector3.Dot(y, axis), Vector3.Dot(z, axis)).magnitude;
                    _block.SetVector("_EchoSize", new Vector4(Width(right), Width(up), 0f, 0f));
                    _block.SetVector("_EchoOffset", _carrierMesh.bounds.center - origin);
                }
                else if (_carrierLine && _carrierLine.positionCount >= 2)
                {
                    _block.SetVector("_EchoSize", new Vector4(_carrierLine.widthMultiplier, 0f, 0f, 0f));
                    _block.SetVector("_Left", _carrierLine.GetPosition(0) - origin);
                    _block.SetVector("_Right", _carrierLine.GetPosition(1) - origin);
                }
            }
            var identity = _tuning.revIdentity;
            _block.SetVector("_SustainTiming", new Vector4(identity.sustainConversion, identity.sustainPulseTime,
                identity.sustainPulseReach, identity.sustainFlashTime));
            _block.SetVector("_Identity", new Vector4(identity.ampContraction, identity.ampBeaconHeight,
                _standingEnd, identity.moteIntensity));
            _block.SetVector("_FieldCentre", _previous);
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
