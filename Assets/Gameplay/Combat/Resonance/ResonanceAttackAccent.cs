namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Rendering;

    // filled energy on attack cores and wavefronts
    public sealed class ResonanceAttackAccent : MonoBehaviour
    {
        private ResonatingAttack _attack;
        private ResonanceVisualTuning _tuning;
        private LineRenderer _edge;

        // cue on the attack: gold edge = RES-ready, hollow bracket = leaves a REV
        private LineRenderer _gold;
        private LineRenderer _hollow;
        private static PlayerAbility[] s_abilities;
        private const int CueArcPoints = 15;
        private const float CueGoldWidth = 0.05f;
        private const float CueArcHalfAngle = 80f;
        private const float CueHollowWidth = 0.025f;
        private const float CueHollowLength = 0.25f;
        private const float CueHollowHalfWidth = 0.26f;
        private Vector3 _previous;
        private Vector3 _direction;
        private float _carryUntil;
        private float _areaStartedAt;
        private Color _hollowColor;
        private bool _area;
        private HarmonicMotif _motif;
        private Player _playerCue;
        private PlayerAbility _cueAbility;
        private bool _cuePending;
        private ResonanceCentreVisual _centreCarry;
        private ResonanceUnifiedVisual _matching;
        private SpriteRenderer _neutral;
        private Reverberation _candidate;
        private float _lastMotionAt;
        private float _motionSpeed;
        private int _contactFrame = -1;
        private readonly RaycastHit[] _obstructions = new RaycastHit[32];
        internal Reverberation DisplayedCandidate => _candidate;
        internal static void AttachPlayer(Player player)
        {
            var cue = player.gameObject.AddComponent<ResonanceAttackAccent>();
            cue._playerCue = player;
            player.AbilityStarted += cue.PreviewUsed;
        }
        private void PreviewUsed(PlayerAbility ability)
        {
            _cuePending = false;
            var attack = _playerCue.Abilities.GetResonanceAttack(ability);

            // REV-only abilities have no RES attack to read tuning from, borrow one of the player's
            var tuning = attack != null ? attack.PresentationTuning : null;
            tuning ??= ResolveTuning();

            if (tuning == null || (!tuning.UnifiedEnabled && attack == null)) return;
            _cueAbility = ability;
            _cuePending = true;
            _tuning = tuning;

            if (_tuning.UnifiedEnabled) return;
            if (_motif == null) _motif = HarmonicMotif.Create(transform, _tuning, _tuning.motif.attackSize);
            _motif.gameObject.SetActive(false);
        }
        private ResonanceVisualTuning ResolveTuning()
        {
            s_abilities ??= (PlayerAbility[])Enum.GetValues(typeof(PlayerAbility));
            foreach (var slot in s_abilities)
            {
                var tuning = _playerCue.Abilities.GetResonanceAttack(slot)?.PresentationTuning;
                if (tuning != null) return tuning;
            }
            return null;
        }
        private void OnDestroy()
        {
            if (_playerCue != null) _playerCue.AbilityStarted -= PreviewUsed;
        }

        internal static void Attach(ResonatingAttack attack, ResonanceVisualTuning tuning)
        {
            if (tuning == null || !tuning.attackAccent.show || tuning.rendering.material == null
                || attack.GetComponent<ResonanceAttackAccent>() != null) return;
            var accent = attack.gameObject.AddComponent<ResonanceAttackAccent>();
            accent._attack = attack;
            accent._tuning = tuning;
            accent._previous = attack.transform.position;
            accent._direction = attack.transform.forward;
            accent._lastMotionAt = Time.time;
            if (tuning.UnifiedEnabled) return;
            accent._edge = accent.CreateLine("RES gold streak", 2, false);
            accent._edge.enabled = false;
            accent._motif = HarmonicMotif.Create(accent.transform, tuning, tuning.motif.attackSize);
            accent._motif.gameObject.SetActive(false);
        }

        internal void PulseCarry() => _carryUntil = Time.time + _tuning.attackAccent.carryPulseDuration;

        internal static void PlayArea(ResonatingAttack attack, ResonanceVisualTuning tuning, Vector3[] points)
        {
            if (!attack.IsReady || tuning == null || !tuning.attackAccent.show || tuning.rendering.material == null) return;
            var accent = new GameObject("RES impact edge") { layer = tuning.Layer }.AddComponent<ResonanceAttackAccent>();

            accent._tuning = tuning;
            accent._area = true;
            accent._areaStartedAt = Time.time;
            accent._edge = accent.CreateLine("Attack footprint", points.Length, true);

            for (var i = 0; i < points.Length; i++) points[i].y = tuning.rendering.groundHeight;
            accent._edge.SetPositions(points);
            accent.ApplyColor(tuning.attackAccent.alpha);

            if (attack.GeneratesReverberation && attack.SourcePlayer != null)
            {
                // dual AoE: gold RES rim plus a hollow inner rim for the REV it leaves
                var centroid = Vector3.zero;
                foreach (var point in points) centroid += point;
                centroid /= points.Length;
                accent._hollow = accent.CreateLine("REV hollow footprint", points.Length, true, CueHollowWidth);

                for (var i = 0; i < points.Length; i++)
                    accent._hollow.SetPosition(i, centroid + (points[i] - centroid) * 0.8f);
                accent._hollowColor = attack.SourcePlayer.CharacterTint;
                accent.ApplyHollowColor(tuning.attackAccent.alpha);
            }
            if (tuning.UnifiedEnabled) return;

            accent._motif = HarmonicMotif.Create(accent.transform, tuning, tuning.motif.attackSize);

            var centre = Vector3.zero;

            foreach (var point in points) centre += point;
            accent._motif.transform.position = centre / points.Length + Vector3.up * tuning.motif.height;
            accent._motif.Set(1f, tuning.colors.res, 1f);
        }

        private LineRenderer CreateLine(string name, int count, bool loop, float width = -1f)
        {
            var go = new GameObject(name) { layer = _tuning.Layer };

            go.transform.SetParent(transform, false);

            var line = go.AddComponent<LineRenderer>();

            line.sharedMaterial = _tuning.rendering.material;
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = count;
            line.widthMultiplier = width > 0f ? width : _tuning.attackAccent.edgeWidth;
            line.sortingOrder = _tuning.rendering.sortingOrder + 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;

            return line;
        }

        private void LateUpdate()
        {
            if (_playerCue != null)
            {
                if (_tuning != null && _tuning.UnifiedEnabled)
                {
                    if (_motif) _motif.gameObject.SetActive(false);

                    var flags = AbilityInteraction.None;

                    if (_cuePending && _playerCue.isActiveAndEnabled && _playerCue.HasActiveInput
                        && _playerCue.Abilities.AnimationPhase == PlayerAttackPhase.Windup)
                        flags = _playerCue.Abilities.GetReadyInteractions(_cueAbility);
                    bool res = (flags & AbilityInteraction.Resonance) != 0;
                    bool rev = (flags & AbilityInteraction.Reverberation) != 0;
                    var head = _playerCue.transform.position + _playerCue.AimDirection * .45f + Vector3.up * .3f;
                    if (res)
                    {
                        _neutral ??= ResonanceUnifiedVisual.CreateSprite("RES ready energy", transform, _tuning.unified.spriteMaterial);
                        ResonanceUnifiedVisual.NeutralTrail(_neutral, _tuning.unified, head, _playerCue.AimDirection, _playerCue.CharacterTint, Time.unscaledTime);
                    }
                    else if (_neutral) _neutral.enabled = false;
                    DrawCue(res, rev, head, _playerCue.AimDirection, _playerCue.CharacterTint, 0f);
                    return;
                }
                HideCue();
                if (_neutral) _neutral.enabled = false;
                if (_motif == null || _tuning == null) return;
                var windup = _cuePending && _playerCue.isActiveAndEnabled && _playerCue.HasActiveInput
                    && _playerCue.Abilities.AnimationPhase == PlayerAttackPhase.Windup
                    && (_playerCue.Abilities.GetReadyInteractions(_cueAbility) & AbilityInteraction.Resonance) != 0;
                _motif.gameObject.SetActive(windup);
                if (windup)
                {
                    _motif.transform.position = _playerCue.transform.position + _playerCue.AimDirection * 0.45f
                        + Vector3.up * (_tuning.motif.height + 0.15f);
                    _motif.Set(1f, _tuning.colors.res, 0.9f);
                }
                return;
            }
            if (_tuning == null) return;
            var settings = _tuning.attackAccent;
            if (_area)
            {
                var progress = (Time.time - _areaStartedAt) / Mathf.Max(0.01f, settings.areaDuration);
                if (progress >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                ApplyColor(settings.alpha * (1f - progress));
                if (_hollow) ApplyHollowColor(settings.alpha * (1f - progress));
                if (_motif) _motif.Set(1f, _tuning.colors.res, 1f - progress);
                return;
            }
            if (_tuning.UnifiedEnabled)
            {
                if (_edge) _edge.enabled = false;
                if (_motif) _motif.gameObject.SetActive(false);
                if (_centreCarry) _centreCarry.gameObject.SetActive(false);
                UpdateUnifiedAttack();
                return;
            }
            ClearMatching();
            if (_neutral) _neutral.enabled = false;

            if (!_edge)
            {
                _edge = CreateLine("RES gold streak", 2, false);
                _motif = HarmonicMotif.Create(transform, _tuning, _tuning.motif.attackSize);
            }

            var position = _attack.transform.position;
            var motion = position - _previous;

            if (motion.sqrMagnitude > 0.000001f) _direction = motion.normalized;

            _previous = position;

            var visible = _attack.IsReady && _attack.CarriesSustain;
            _edge.enabled = visible;

            var centrePrefab = _tuning.CentreArtwork(ReverberationGlyph.Sustain);
            if (_centreCarry == null && centrePrefab != null && _attack.CarriesSustain)
                _centreCarry = Instantiate(centrePrefab, transform, false);
            var centreVisible = visible && centrePrefab != null;
            if (_centreCarry != null)
            {
                _centreCarry.gameObject.SetActive(centreVisible);
                if (centreVisible)
                {
                    _centreCarry.transform.position = _attack.HitVolume.bounds.center + Vector3.up * 0.1f;
                    _centreCarry.Present(_attack.HasPendingSustain ? _tuning.colors.activation : _tuning.colors.res,
                        0.9f, _tuning.motif.attackSize * (_attack.HasPendingSustain ? 1.45f : 1f));
                }
            }
            _motif.gameObject.SetActive(visible && !centreVisible);

            if (!visible) return;

            _motif.transform.position = _attack.HitVolume.bounds.center + Vector3.up * 0.1f;
            _motif.Set(1f, _attack.HasPendingSustain ? _tuning.colors.activation : _tuning.colors.res,
                0.9f, (_attack.HasPendingSustain ? 1.45f : 1f)
                    * (1f + _tuning.receptor.pulseAmount * Mathf.Sin(Time.time * _tuning.receptor.pulseSpeed)));
            var pulse = Mathf.Clamp01((_carryUntil - Time.time) / Mathf.Max(0.01f, settings.carryPulseDuration));
            var scale = Mathf.Lerp(1f, settings.carryPulseScale, pulse);
            var centre = _attack.HitVolume.bounds.center;

            _edge.SetPosition(0, centre - _direction * settings.size * scale);
            _edge.SetPosition(1, centre);
            _edge.widthMultiplier = settings.edgeWidth * scale;
            ApplyColor(settings.alpha * (_attack.HasPendingSustain ? 1f : 0.65f));
        }

        internal void SuccessfulContact()
        {
            _contactFrame = Time.frameCount;
            ClearMatching();
            if (_neutral) _neutral.enabled = false;
        }
        private void ClearMatching()
        {
            _candidate = null;
            if (_matching)
            {
                _matching.gameObject.SetActive(false);
                Destroy(_matching.gameObject);
                _matching = null;
            }
        }
        private void OnDisable()
        {
            ClearMatching();
            if (_neutral) _neutral.enabled = false;
            if (_edge) _edge.enabled = false;
            if (_motif) _motif.gameObject.SetActive(false);
            HideCue();
        }
        private void UpdateUnifiedAttack()
        {
            if (!_attack)
            {
                ClearMatching();
                if (_neutral) _neutral.enabled = false;
                HideCue();
                return;
            }

            bool contact = _contactFrame == Time.frameCount;
            bool res = _attack.IsReady && !contact;
            bool rev = _attack.GeneratesReverberation && _attack.SourcePlayer != null && !contact;

            var position = _attack.HitVolume.bounds.center;
            var motion = _attack.transform.position - _previous;
            _previous = _attack.transform.position;
            if (motion.sqrMagnitude > .000001f)
            {
                _direction = motion.normalized;
                _motionSpeed = motion.magnitude / Mathf.Max(.001f, Time.time - _lastMotionAt);
                _lastMotionAt = Time.time;
            }

            float cueRadius = .15f;
            if (_attack.HitVolume is SphereCollider body)
            {
                var s = body.transform.lossyScale;
                cueRadius = body.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            }
            DrawCue(res, rev, position, _direction, _attack.SourcePlayer ? _attack.SourcePlayer.CharacterTint : _tuning.colors.rev, cueRadius);

            if (!res)
            {
                ClearMatching();
                if (_neutral) _neutral.enabled = false;
                return;
            }

            // fixed step projectiles need a stable display between physics frames
            float speed = Time.time - _lastMotionAt < .05f ? _motionSpeed : 0;
            var selected = speed > .01f ? SelectCandidate(position, _direction, speed) : null;
            if (selected != _candidate)
            {
                ClearMatching();
                _candidate = selected;
                if (selected) _matching = ResonanceUnifiedVisual.Create(transform, _tuning, selected.Effect.Glyph, true);
            }
            if (_matching)
            {
                _matching.transform.position = position;
                _matching.Present(_attack.SourcePlayer.CharacterTint, 1, _tuning.unified.incomingDiameter);
                _matching.DrawIncoming(_direction);
                if (_neutral) _neutral.enabled = false;
            }
            else
            {
                _neutral ??= ResonanceUnifiedVisual.CreateSprite("Neutral RES energy / no certain match", transform, _tuning.unified.spriteMaterial);
                bool visible = _attack.IsReady && Time.time - _lastMotionAt < .08f;
                _neutral.enabled = visible;
                if (visible)
                {
                    var hue = _attack.HasPendingSustain ? _tuning.unified.whiteGold : _attack.SourcePlayer.CharacterTint;
                    ResonanceUnifiedVisual.NeutralTrail(_neutral, _tuning.unified, position, _direction, hue, Time.unscaledTime);
                }
            }
        }

        // for visual effects only
        private Reverberation SelectCandidate(Vector3 start, Vector3 direction, float speed)
        {
            if (_attack.HitVolume is not SphereCollider sphere) return null;
            var scale = sphere.transform.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var t = _tuning.unified;
            float reach = speed * t.candidateSeconds;
            int blockers = Physics.SphereCastNonAlloc(start, radius, direction, _obstructions, reach, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < blockers; i++)
            {
                var hit = _obstructions[i];
                if (hit.collider != sphere
                    && hit.collider.GetComponentInParent<Player>() != _attack.SourcePlayer
                    && _attack.CanHit(hit.collider))
                    reach = Mathf.Min(reach, hit.distance);
            }
            // too many candidates to show a reliable path
            if (blockers == _obstructions.Length) return null;
            var end = start + direction * reach;
            Reverberation first = null;
            float nearest = float.PositiveInfinity;
            bool ambiguous = false;
            foreach (var field in Reverberation.Active)
            {
                if (!field || !field.IsAvailable || field.Creator == _attack.SourcePlayer
                    || !_attack.Accepts(field.Effect) || !_attack.CanHit(field.Volume)) continue;
                if (!ReverberationOverlap.OverlapsSweep(field, start, end, radius, Camera.main)) continue;

                // bisect for the first overlapping point along the sweep
                float low = 0;
                float high = 1;
                for (int n = 0; n < 10; n++)
                {
                    float middle = (low + high) * .5f;
                    if (ReverberationOverlap.OverlapsSweep(field, start, Vector3.Lerp(start, end, middle), radius, Camera.main)) high = middle;
                    else low = middle;
                }

                float arrival = high * reach / speed;
                if (first == null)
                {
                    first = field;
                    nearest = arrival;
                    continue;
                }
                if (Mathf.Abs(arrival - nearest) <= t.candidateSeparationSeconds && field.Effect.Glyph != first.Effect.Glyph) ambiguous = true;
                else if (arrival < nearest - t.candidateSeparationSeconds) ambiguous = false;
                if (arrival < nearest)
                {
                    nearest = arrival;
                    first = field;
                }
            }
            return ambiguous ? null : first;
        }

        private void HideCue()
        {
            if (_gold) _gold.enabled = false;
            if (_hollow && !_area) _hollow.enabled = false;
        }

        // gold edge ahead = RES-ready, hollow bracket behind = leaves a REV, both = dual
        private void DrawCue(bool res, bool rev, Vector3 head, Vector3 direction, Color hue, float radius)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            if (res)
            {
                if (_gold == null)
                {
                    // thin tapered arc, brightest at the front
                    _gold = CreateLine("RES gold leading edge", CueArcPoints, false, CueGoldWidth);
                    _gold.widthCurve = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.3f));
                    var edge = _tuning.colors.res;
                    var core = Color.Lerp(edge, Color.white, 0.2f);
                    var gradient = new Gradient();
                    gradient.SetKeys(
                        new[] { new GradientColorKey(edge, 0f), new GradientColorKey(core, 0.5f), new GradientColorKey(edge, 1f) },
                        new[] { new GradientAlphaKey(0.2f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0.2f, 1f) });
                    _gold.colorGradient = gradient;
                }

                // hug the attack's leading surface instead of floating in front
                var arcRadius = Mathf.Max(radius, 0.2f) + 0.07f;
                _gold.enabled = true;
                for (var i = 0; i < CueArcPoints; i++)
                {
                    var angle = Mathf.Lerp(-CueArcHalfAngle, CueArcHalfAngle, i / (CueArcPoints - 1f));
                    _gold.SetPosition(i, head + Quaternion.AngleAxis(angle, Vector3.up) * direction * arcRadius);
                }
            }
            else if (_gold) _gold.enabled = false;
            if (rev)
            {
                _hollow ??= CreateLine("REV hollow accent", 4, true, CueHollowWidth);
                var back = head - direction * (radius + 0.03f);
                var inner = Vector3.Cross(Vector3.up, direction) * CueHollowHalfWidth;
                var length = direction * CueHollowLength;
                _hollow.enabled = true;
                _hollow.SetPosition(0, back + inner);
                _hollow.SetPosition(1, back + inner - length);
                _hollow.SetPosition(2, back - inner - length);
                _hollow.SetPosition(3, back - inner);
                hue.a = 0.9f;
                _hollow.startColor = hue;
                _hollow.endColor = hue;
            }
            else if (_hollow) _hollow.enabled = false;
        }

        private void ApplyHollowColor(float alpha)
        {
            var color = _hollowColor;
            color.a = alpha;
            _hollow.startColor = color;
            _hollow.endColor = color;
        }

        private void ApplyColor(float alpha)
        {
            var color = _tuning.colors.res;
            color.a = alpha;
            _edge.startColor = color;
            color = _tuning.colors.activation;
            color.a = alpha;
            _edge.endColor = color;
        }
    }
}
