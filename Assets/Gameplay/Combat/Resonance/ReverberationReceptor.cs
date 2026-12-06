namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// hollow receptor with the effect glyph for one REV (or an activated sustain field), the RES symbol fills it on
    /// activation. driven by <see cref="ResonanceResolver.Activated"/> and the field's expiry
    /// </summary>
    public sealed class ReverberationReceptor : MonoBehaviour
    {
        private ResonanceVisualTuning _tuning;
        private HarmonicMotif _motif;
        private LineRenderer[] _harmonics;
        private float _radius;
        private ReverberationGlyph _glyph;
        private SpriteRenderer _ring;
        private SpriteRenderer _glyphRenderer;
        private SpriteRenderer _token;
        private SpriteRenderer _tokenCore;
        private ParticleSystem _ambient;
        private float _diameter;
        private float _startedAt;
        private float _expiresAt;
        private float _expiryFade;
        private bool _active;
        private bool _completing;
        private bool _landed;
        private float _completedAt;
        private Vector3 _tokenFrom;
        private ResonanceCentreVisual _centre;
        private bool _centreMode;
        private bool _unifiedMode;
        private ResonanceUnifiedVisual _unified;
        private LineRenderer _footprint;
        private Renderer[] _fieldAura;
        private bool[] _fieldAuraSuppression;

        internal float ConsumedLifetime => _tuning.activation.completeDuration + _tuning.activation.snapDuration
            + _tuning.activation.holdDuration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            ResonanceResolver.Activated -= OnActivated;
            ResonanceResolver.Activated += OnActivated;
        }

        private static void OnActivated(ResonanceActivation activation)
        {
            var field = activation.Reverberation;
            var debug = activation.Resonator != null ? activation.Resonator.Session?.Debug : null;
            if (debug != null && debug.ShowReverberationAreas)
                Debug.Log($"RES activated {activation.Effect.name}: field by {activation.Creator.name} at {activation.Position}, "
                    + $"{activation.Resonator.name}'s contact {activation.AttackContact}", field);
            if (activation.Effect.Visuals != null && activation.Effect.Visuals.UnifiedEnabled)
            {
                activation.Attack.GetComponent<ResonanceAttackAccent>()?.SuccessfulContact();
                if (field.Receptor != null)
                {
                    field.Receptor.CompleteUnified(activation.Creator.PlayerColor, activation.AttackContact, activation.Resonator.PlayerColor);
                }
                else
                {
                    var visual = ResonanceUnifiedVisual.Create(field.transform, activation.Effect.Visuals, activation.Effect.Glyph);
                    if (visual != null)
                    {
                        visual.transform.position = field.GroundAimPoint + Vector3.up * activation.Effect.Visuals.rendering.groundHeight;
                        visual.Present(activation.Creator.PlayerColor, 1, activation.Effect.Visuals.receptor.maxDiameter);
                        visual.PresentField(field);
                        visual.ActivateOnce(activation.AttackContact, activation.Resonator.PlayerColor);
                    }
                }
                return;
            }
            if (field.Receptor != null && field.Receptor.CompleteCentre(activation.Creator.PlayerColor)) return;
            var centrePrefab = activation.Effect.Visuals != null
                ? activation.Effect.Visuals.CentreArtwork(activation.Effect.Glyph) : null;
            if (centrePrefab != null)
            {
                // fields without an aura or receptor still get the success artwork
                var visual = Instantiate(centrePrefab, field.transform, false);
                var centre = field.GroundAimPoint;
                centre.y = activation.Effect.Visuals.rendering.groundHeight;
                visual.transform.position = centre;
                var shape = field.FootprintShape;
                var radius = shape.outerRadius;
                if (shape.kind == Game50033.Examples.ReverberationFieldShapeKind.AnnularSector)
                    radius = Mathf.Min((shape.outerRadius - shape.innerRadius) * 0.5f,
                        (shape.outerRadius + shape.innerRadius) * 0.5f
                        * Mathf.Sin(Mathf.Min(shape.sweepAngle, 180f) * 0.5f * Mathf.Deg2Rad));
                visual.Present(activation.Creator.PlayerColor, 1f,
                    Mathf.Min(activation.Effect.Visuals.receptor.maxDiameter,
                        2f * radius * field.FootprintScale * activation.Effect.Visuals.receptor.footprintFraction));
                visual.ActivateOnce();
                return;
            }
            // old presentation stays available through the fallback toggle
            if (field.Receptor != null) field.Receptor.gameObject.SetActive(false);
            if (activation.Effect.Visuals != null) ResonanceFootprintPulse.Play(activation.Effect.Visuals, field, activation.AttackContact, activation.Attack);
        }

        /// <param name="centre">Ground position of the receptor.</param>
        /// <param name="radius">Radius of the footprint the receptor sits in, in world units.</param>
        /// <param name="active">An already activated Sustain field rather than an available REV.</param>
        internal static ReverberationReceptor Create(Transform parent, ResonanceVisualTuning tuning, ReverberationGlyph glyph,
            Vector3 centre, float radius, float expiresAt, bool active)
        {
            if (tuning == null || tuning.rendering.material == null
                || (!active && !tuning.UnifiedEnabled && !tuning.receptor.showReceptor && tuning.CentreArtwork(glyph) == null)) return null;
            var go = new GameObject(active ? "Sustain marker" : "REV receptor") { layer = tuning.Layer };
            go.transform.SetParent(parent, false);
            // parent may be a scaled legacy root, keep world size simple
            var scale = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
                1f / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
            go.transform.position = new Vector3(centre.x, tuning.rendering.groundHeight, centre.z);
            var receptor = go.AddComponent<ReverberationReceptor>();
            receptor.Setup(tuning, glyph, radius, expiresAt, active);
            return receptor;
        }

        private void Setup(ResonanceVisualTuning tuning, ReverberationGlyph glyph, float radius, float expiresAt, bool active)
        {
            _tuning = tuning;
            _radius = radius;
            _glyph = glyph;
            _active = active;
            _startedAt = Time.time;
            _expiresAt = expiresAt;
            _expiryFade = active ? tuning.sustain.fadeDuration : tuning.receptor.expiryFadeDuration;
            var settings = tuning.receptor;
            _unifiedMode = tuning.UnifiedEnabled;
            if (_unifiedMode)
            {
                _centreMode = false;
                _unified = ResonanceUnifiedVisual.Create(transform, tuning, glyph, active);

                var edge = new GameObject("Functional activation boundary") { layer = tuning.Layer };
                edge.transform.SetParent(transform, false);
                _footprint = edge.AddComponent<LineRenderer>();
                _footprint.sharedMaterial = tuning.rendering.material;
                _footprint.useWorldSpace = true;
                _footprint.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                UpdateUnified();
                return;
            }
            var centrePrefab = tuning.CentreArtwork(glyph);
            _centreMode = centrePrefab != null;
            if (_centreMode)
            {
                _centre = Instantiate(centrePrefab, transform, false);
                ApplyCentre();
                return;
            }
            var sprites = tuning.GetGlyph(glyph);
            if (active)
            {
                // activated sustain keeps a filled gold glyph under a spinning ring
                _diameter = Mathf.Min(settings.maxDiameter, 2f * radius * settings.footprintFraction);
                _ring = tuning.CreateGroundSprite("Ring", transform, tuning.sustain.ring, 0);
                _glyphRenderer = tuning.CreateGroundSprite("Glyph", transform, sprites.filled, 1);
                Fit(_ring, 2f * radius * tuning.sustain.ringFraction);
                return;
            }

            _diameter = Mathf.Min(settings.maxDiameter, 2f * radius * settings.footprintFraction);
            _ring = tuning.CreateGroundSprite("Ring", transform, settings.ringOutline, 0);
            _glyphRenderer = tuning.CreateGroundSprite("Glyph", transform, sprites.outline, 1);
            _glyphRenderer.enabled = settings.showGlyph;
            _token = tuning.CreateGroundSprite("RES token", transform, tuning.attackAccent.token, 3);
            _token.enabled = false;
            _tokenCore = tuning.CreateGroundSprite("RES token core", transform, tuning.attackAccent.token, 4);
            _tokenCore.enabled = false;
            if (settings.particleSprite != null && settings.particleRate > 0f)
            {
                _ambient = tuning.CreateParticles("Ambient", transform, settings.particleSprite,
                    settings.particleLifetime, settings.particleSize);
                var main = _ambient.main;
                main.loop = true;
                main.startSpeed = 0f;
                var velocity = _ambient.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = 0f;
                velocity.z = 0f;
                velocity.y = settings.particleRise;
                var emission = _ambient.emission;
                emission.enabled = true;
                emission.rateOverTime = settings.particleRate;
                var shape = _ambient.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = _diameter * 0.45f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                _ambient.Play();
            }
            _ring.enabled = false;
            _glyphRenderer.enabled = false;
            _motif = HarmonicMotif.Create(transform, tuning, tuning.motif.fieldSize);
            _harmonics = new LineRenderer[glyph == ReverberationGlyph.Sustain ? 3 : 2];
            for (var i = 0; i < _harmonics.Length; i++)
            {
                var band = new GameObject(glyph == ReverberationGlyph.Sustain ? "Harmonic arch" : "Melodic ribbon") { layer = tuning.Layer };
                band.transform.SetParent(transform, false);
                var line = band.AddComponent<LineRenderer>();
                line.sharedMaterial = tuning.rendering.material;
                line.useWorldSpace = true;
                line.positionCount = 25;
                line.widthMultiplier = tuning.motif.lineWidth;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                _harmonics[i] = line;
            }
            Apply();
        }

        /// <summary>RES symbol travels from the contact into the receptor, which then snaps filled</summary>
        internal void Complete(Vector3 attackContact)
        {
            if (_active || _completing) return;
            _completing = true;
            _completedAt = Time.time;
            _tokenFrom = attackContact;
            if (_ambient != null) _ambient.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (_token.sprite != null) _token.enabled = _tokenCore.enabled = true;
        }

        private void Update()
        {
            // toggle also applies to fields that already exist
            bool presentationChanged = _unifiedMode != _tuning.UnifiedEnabled
                || (!_unifiedMode && (_tuning.CentreArtwork(_glyph) != null) != _centreMode);
            if (presentationChanged && !_completing)
            {
                foreach (Transform child in transform)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                _unified = null;
                _footprint = null;
                RestoreAura();
                _centre = null;
                _motif = null;
                _harmonics = null;
                _ambient = null;
                Setup(_tuning, _glyph, _radius, _expiresAt, _active);
            }
            if (_unifiedMode)
            {
                UpdateUnified();
                return;
            }
            if (_centreMode)
            {
                ApplyCentre();
                return;
            }
            if (_active) UpdateActive();
            else if (_completing) UpdateCompleting();
            else Apply();
        }

        private void UpdateUnified()
        {
            var field = GetComponentInParent<Reverberation>();
            var sustain = field == null ? GetComponentInParent<SustainField>() : null;
            var creator = field != null ? field.Creator : sustain != null ? sustain.Creator : null;
            var hue = creator != null ? creator.PlayerColor : _tuning.colors.rev;
            if (field != null) transform.position = field.GroundAimPoint + Vector3.up * _tuning.rendering.groundHeight;

            float spawn = _tuning.receptor.fadeInDuration > 0
                ? Mathf.Clamp01((Time.time - _startedAt) / _tuning.receptor.fadeInDuration)
                : 1;
            float expiry = _expiryFade > 0 ? Mathf.Clamp01((_expiresAt - Time.time) / _expiryFade) : 1;
            float footprintScale = field != null ? field.FootprintScale : 1;
            float diameter = Mathf.Min(_tuning.receptor.maxDiameter, 2 * _radius * footprintScale * _tuning.receptor.footprintFraction);
            _unified?.Present(hue, spawn * expiry, diameter);
            if (field != null) _unified?.PresentField(field);

            // hide the old aura while the unified one stands in for it
            if (_fieldAura == null)
            {
                var aura = transform.parent.GetComponentInChildren<Game50033.Examples.ReverberationEnergyField>(true);
                if (aura != null)
                {
                    _fieldAura = aura.GetComponentsInChildren<Renderer>(true);
                    _fieldAuraSuppression = new bool[_fieldAura.Length];
                    for (int i = 0; i < _fieldAura.Length; i++) _fieldAuraSuppression[i] = _fieldAura[i].forceRenderingOff;
                }
            }
            if (_fieldAura != null)
            {
                foreach (var r in _fieldAura)
                {
                    if (r != null) r.forceRenderingOff = true;
                }
            }

            if (_footprint == null) return;

            _footprint.widthMultiplier = _tuning.unified.footprintWidth;
            var color = hue;
            color.a = _tuning.unified.footprintAlpha * spawn * expiry;
            _footprint.startColor = color;
            _footprint.endColor = color;

            if (field != null && field.FootprintEdges != null && field.FootprintEdges.Length > 0)
            {
                var strip = new ReverberationOverlap.FootprintStrip(field);
                int count = strip.SegmentCount;
                bool sector = field.FootprintShape.kind == Game50033.Examples.ReverberationFieldShapeKind.AnnularSector;
                _footprint.positionCount = sector ? (count + 1) * 2 : count + 1;
                _footprint.loop = true;

                var origin = field.GroundOrigin + Vector3.up * _tuning.rendering.groundHeight;
                for (int i = 0; i <= count; i++)
                {
                    strip.GetEdge(i, out var inner, out var outer);
                    _footprint.SetPosition(i, origin + outer * field.FootprintScale);
                    if (sector) _footprint.SetPosition(2 * count + 1 - i, origin + inner * field.FootprintScale);
                }
            }
            else
            {
                _footprint.positionCount = 48;
                _footprint.loop = true;
                for (int i = 0; i < 48; i++)
                {
                    float angle = i * Mathf.PI * 2 / 48;
                    _footprint.SetPosition(i, transform.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * _radius);
                }
            }
        }

        private void RestoreAura()
        {
            if (_fieldAura != null)
            {
                for (int i = 0; i < _fieldAura.Length; i++)
                {
                    if (_fieldAura[i] != null) _fieldAura[i].forceRenderingOff = _fieldAuraSuppression[i];
                }
            }
            _fieldAura = null;
            _fieldAuraSuppression = null;
        }

        private void CompleteUnified(Color hue, Vector3 contact, Color incomingHue)
        {
            if (_unified == null) return;

            _unified.Present(hue, 1, Mathf.Min(_tuning.receptor.maxDiameter, 2 * _radius * _tuning.receptor.footprintFraction));
            _unified.PresentField(GetComponentInParent<Reverberation>());
            _unified.ActivateOnce(contact, incomingHue);
            _unified = null;
            if (_footprint != null) _footprint.enabled = false;

            // keep the old aura hidden until the consumed field is cleaned up
            enabled = false;
        }

        private void OnDestroy() => RestoreAura();

        private void ApplyCentre()
        {
            if (_centre == null) return;
            var field = GetComponentInParent<Reverberation>();
            var sustain = field == null ? GetComponentInParent<SustainField>() : null;
            var creator = field != null ? field.Creator : sustain != null ? sustain.Creator : null;
            var hue = creator != null ? creator.PlayerColor : _tuning.colors.rev;
            var remaining = Mathf.Max(0f, _expiresAt - Time.time);
            var spawn = _tuning.receptor.fadeInDuration > 0f
                ? Mathf.SmoothStep(0f, 1f, (Time.time - _startedAt) / _tuning.receptor.fadeInDuration) : 1f;
            var expiry = _expiryFade > 0f ? Mathf.SmoothStep(0f, 1f, remaining / _expiryFade) : 1f;
            var scale = field != null ? field.FootprintScale : 1f;
            if (field != null)
            {
                var centre = field.GroundAimPoint;
                centre.y = _tuning.rendering.groundHeight;
                transform.position = centre;
            }
            _centre.Present(hue, spawn * expiry,
                Mathf.Min(_tuning.receptor.maxDiameter, 2f * _radius * scale * _tuning.receptor.footprintFraction));
        }

        private bool CompleteCentre(Color creatorColor)
        {
            if (_tuning.CentreArtwork(_glyph) == null) return false;
            // mode may have changed since last update
            if (_centre == null) _centre = Instantiate(_tuning.CentreArtwork(_glyph), transform, false);
            ApplyCentre();
            _centre.Present(creatorColor, 1f, _centre.transform.lossyScale.x * _centre.Artwork.referenceDiameter);
            _centre.ActivateOnce();
            _centre = null;
            gameObject.SetActive(false);
            return true;
        }

        private void UpdateActive()
        {
            var settings = _tuning.sustain;
            var remaining = Mathf.Max(0f, _expiresAt - Time.time);
            var fade = _expiryFade > 0f ? Mathf.SmoothStep(0f, 1f, remaining / _expiryFade) : 1f;
            _ring.transform.rotation = Quaternion.Euler(90f, Time.time * settings.ringSpin, 0f);
            var pulse = 1f + _tuning.receptor.pulseAmount * Mathf.Sin(Time.time * _tuning.receptor.pulseSpeed);
            Fit(_glyphRenderer, _diameter * _tuning.receptor.glyphScale * pulse);
            Tint(_ring, _tuning.colors.res, settings.ringAlpha * fade);
            Tint(_glyphRenderer, _tuning.colors.activation, _tuning.receptor.glyphAlpha * fade);
        }

        private void UpdateCompleting()
        {
            var settings = _tuning.activation;
            var elapsed = Time.time - _completedAt;
            var travel = Mathf.Clamp01(elapsed / settings.completeDuration);
            if (travel < 1f)
            {
                // amber symbol shrinks into the receptor while the outline takes its colour
                var from = _tokenFrom;
                from.y = transform.position.y;
                var eased = travel * travel;
                var tint = Color.Lerp(_tuning.colors.rev, _tuning.colors.res, eased);
                _token.transform.position = Vector3.Lerp(from, transform.position, eased);
                // ends at the receptor size, flat in the same plane, so it completes the circle
                var size = Mathf.Lerp(_tuning.attackAccent.size, _diameter, eased);
                _tokenCore.transform.position = _token.transform.position;
                Fit(_token, size);
                Fit(_tokenCore, size * _tuning.attackAccent.coreScale);
                Tint(_token, _tuning.colors.res, 1f);
                Tint(_tokenCore, _tuning.colors.activation, 1f);
                Tint(_ring, tint, _tuning.receptor.ringAlpha);
                Tint(_glyphRenderer, tint, _tuning.receptor.glyphAlpha);
                return;
            }

            if (!_landed)
            {
                // on match: snap to the filled white-gold symbol and fire the burst once
                _landed = true;
                _token.enabled = _tokenCore.enabled = false;
                _glyphRenderer.enabled = _tuning.receptor.showGlyph || _tuning.receptor.showGlyphOnActivation;
                var sprites = _tuning.GetGlyph(_glyph);
                if (_tuning.receptor.ringFilled != null) _ring.sprite = _tuning.receptor.ringFilled;
                if (sprites.filled != null) _glyphRenderer.sprite = sprites.filled;
                _tuning.PlayActivationBurst(transform.position);
            }
            var after = elapsed - settings.completeDuration;
            var punch = 1f + (settings.snapScale - 1f) * (1f - Mathf.Clamp01(after / settings.snapDuration));
            var fade = settings.holdDuration > 0f
                ? 1f - Mathf.SmoothStep(0f, 1f, (after - settings.snapDuration) / settings.holdDuration) : 1f;
            Fit(_ring, _diameter * punch);
            Fit(_glyphRenderer, _diameter * _tuning.receptor.glyphScale * punch);
            // completed circle snaps filled white-gold, then fades
            Tint(_ring, _tuning.colors.activation, 0.85f * fade);
            Tint(_glyphRenderer, _tuning.colors.activation, fade);
        }

        private void Apply()
        {
            var settings = _tuning.receptor;
            var now = Time.time;
            var spawn = settings.fadeInDuration > 0f ? Mathf.SmoothStep(0f, 1f, (now - _startedAt) / settings.fadeInDuration) : 1f;
            var remaining = Mathf.Max(0f, _expiresAt - now);
            var expiry = _expiryFade > 0f ? Mathf.SmoothStep(0f, 1f, remaining / _expiryFade) : 1f;
            var opacity = spawn * expiry;
            var pulse = 1f + settings.pulseAmount * Mathf.Sin(now * settings.pulseSpeed);
            if (_motif != null)
            {
                _motif.transform.position = transform.position + Vector3.up * (_tuning.motif.height
                    + Mathf.Sin(now * settings.pulseSpeed) * _tuning.motif.hover);
                _motif.Set(0f, _tuning.colors.res, opacity, pulse);
            }
            if (_harmonics != null)
            {
                for (var band = 0; band < _harmonics.Length; band++)
                {
                    var line = _harmonics[band];
                    for (var i = 0; i < line.positionCount; i++)
                    {
                        var phase = i / (float)(line.positionCount - 1);
                        var angle = phase * Mathf.PI * 1.4f + band * Mathf.PI + now * _tuning.motif.bandSpeed;
                        var reach = Mathf.Min(_radius * 0.65f, _tuning.motif.bandReach) * (0.65f + band * 0.12f);
                        var height = _glyph == ReverberationGlyph.Sustain
                            ? Mathf.Sin(phase * Mathf.PI) * (_tuning.motif.bandHeight + band * 0.15f)
                            : 0.25f + Mathf.Sin(angle * 1.5f + now) * 0.15f + band * 0.14f;
                        line.SetPosition(i, transform.position + new Vector3(Mathf.Cos(angle) * reach, height, Mathf.Sin(angle) * reach));
                    }
                    var bandColor = _tuning.colors.res;
                    bandColor.a = opacity * _tuning.motif.bandAlpha;
                    line.startColor = bandColor;
                    bandColor.a = 0f;
                    line.endColor = bandColor;
                }
            }
            Fit(_ring, _diameter * pulse);
            Fit(_glyphRenderer, _diameter * settings.glyphScale * pulse);
            Tint(_ring, _tuning.colors.rev, settings.ringAlpha * opacity);
            Tint(_glyphRenderer, _tuning.colors.rev, settings.glyphAlpha * opacity);
            if (_ambient != null)
            {
                var color = _tuning.colors.rev;
                color.a = opacity;
                var main = _ambient.main;
                main.startColor = color;
            }
        }

        private static void Fit(SpriteRenderer renderer, float diameter)
        {
            if (renderer.sprite == null) return;
            renderer.transform.localScale = Vector3.one * (diameter / Mathf.Max(0.0001f, renderer.sprite.bounds.size.x));
        }

        private static void Tint(SpriteRenderer renderer, Color color, float alpha)
        {
            color.a = alpha;
            renderer.color = color;
        }
    }
}
