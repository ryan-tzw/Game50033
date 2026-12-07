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

        private static PlayerAbility[] s_abilities;
        private Vector3 _previous;
        private Vector3 _direction;
        private float _carryUntil;
        private float _areaStartedAt;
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
            accent._edge = accent.CreateStreak();
            accent._edge.enabled = false;
            accent._motif = HarmonicMotif.Create(accent.transform, tuning, tuning.motif.attackSize);
            accent._motif.gameObject.SetActive(false);
        }

        internal void PulseCarry() => _carryUntil = Time.time + _tuning.attackAccent.carryPulseDuration;

        internal static void PlayArea(ResonatingAttack attack, ResonanceVisualTuning tuning, Vector3[] points)
        {
            if (!attack.IsReady || tuning == null || tuning.UnifiedEnabled
                || !tuning.attackAccent.show || tuning.rendering.material == null) return;
            var accent = new GameObject("RES impact motif") { layer = tuning.Layer }.AddComponent<ResonanceAttackAccent>();

            accent._tuning = tuning;
            accent._area = true;
            accent._areaStartedAt = Time.time;
            accent._motif = HarmonicMotif.Create(accent.transform, tuning, tuning.motif.attackSize);

            var centre = Vector3.zero;
            foreach (var point in points) centre += point;
            centre /= points.Length;
            centre.y = tuning.rendering.groundHeight + tuning.motif.height;
            accent._motif.transform.position = centre;
            accent._motif.Set(1f, tuning.colors.res, 1f);
        }

        private LineRenderer CreateStreak()
        {
            var go = new GameObject("RES gold streak") { layer = _tuning.Layer };

            go.transform.SetParent(transform, false);

            var line = go.AddComponent<LineRenderer>();

            line.sharedMaterial = _tuning.rendering.material;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = _tuning.attackAccent.edgeWidth;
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

                    bool res = _cuePending && _playerCue.isActiveAndEnabled && _playerCue.HasActiveInput
                        && _playerCue.Abilities.AnimationPhase == PlayerAttackPhase.Windup
                        && (_playerCue.Abilities.GetReadyInteractions(_cueAbility) & AbilityInteraction.Resonance) != 0;
                    var head = _playerCue.transform.position + _playerCue.AimDirection * .45f + Vector3.up * .3f;
                    if (res)
                    {
                        _neutral ??= ResonanceUnifiedVisual.CreateSprite("RES ready energy", transform, _tuning.unified.spriteMaterial);
                        ResonanceUnifiedVisual.NeutralTrail(_neutral, _tuning.unified, head, _playerCue.AimDirection, _playerCue.CharacterTint, Time.unscaledTime);
                    }
                    else if (_neutral) _neutral.enabled = false;
                    return;
                }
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
                _edge = CreateStreak();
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
        }
        private void UpdateUnifiedAttack()
        {
            if (!_attack)
            {
                ClearMatching();
                if (_neutral) _neutral.enabled = false;
                return;
            }

            bool contact = _contactFrame == Time.frameCount;
            bool res = _attack.IsReady && !contact;

            var position = _attack.HitVolume.bounds.center;
            var motion = _attack.transform.position - _previous;
            _previous = _attack.transform.position;
            if (motion.sqrMagnitude > .000001f)
            {
                _direction = motion.normalized;
                _motionSpeed = motion.magnitude / Mathf.Max(.001f, Time.time - _lastMotionAt);
                _lastMotionAt = Time.time;
            }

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
