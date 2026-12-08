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

        private static PlayerAbility[] s_abilities;
        private Vector3 _previous;
        private Vector3 _direction;
        private float _areaStartedAt;
        private bool _area;
        private HarmonicMotif _motif;
        private Player _playerCue;
        private PlayerAbility _cueAbility;
        private bool _cuePending;
        private ResonanceUnifiedVisual _matching;
        private ResonanceActivationVisual _neutral;
        private ResonanceActivationVisual _amp;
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
            StopAmp();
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
        }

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
                        if (!_neutral) _neutral = ResonanceActivationVisual.CreateTrail(transform, _tuning);
                        if (_neutral) _neutral.DrawTrail(head, _playerCue.AimDirection, _playerCue.CharacterTint, Time.unscaledTime);
                    }
                    else if (_neutral) _neutral.Hide();
                    return;
                }
                if (_neutral) _neutral.Hide();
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
                if (_motif) _motif.gameObject.SetActive(false);
                UpdateUnifiedAttack();
                return;
            }
            ClearMatching();
            if (_neutral) _neutral.Hide();

        }

        internal void Amplify(ResonanceVisualTuning visuals, Vector3 direction)
        {
            if ((_amp && _amp.Follows(_attack)) || _attack.HitVolume is not SphereCollider sphere) return;
            var scale = sphere.transform.lossyScale;
            float diameter = 2f * sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            _amp = ResonanceActivationVisual.FollowProjectile(visuals, transform, direction,
                Mathf.Max(visuals.unified.trailWidth, diameter), amplification: true, attack: _attack);
        }

        private void StopAmp()
        {
            if (_amp && _amp.Follows(_attack)) _amp.Stop();
            _amp = null;
        }

        internal void SuccessfulContact()
        {
            _contactFrame = Time.frameCount;
            ClearMatching();
            if (_neutral) _neutral.Hide();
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
            StopAmp();
            if (_neutral) _neutral.Hide();
            if (_motif) _motif.gameObject.SetActive(false);
        }
        private void UpdateUnifiedAttack()
        {
            if (!_attack)
            {
                ClearMatching();
                if (_neutral) _neutral.Hide();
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
                if (!_attack.IsReady) StopAmp();
                ClearMatching();
                if (_neutral) _neutral.Hide();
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
                if (_neutral) _neutral.Hide();
            }
            else
            {
                bool visible = _attack.IsReady && Time.time - _lastMotionAt < .08f;
                if (visible)
                {
                    if (!_neutral) _neutral = ResonanceActivationVisual.CreateTrail(transform, _tuning);
                    if (_neutral) _neutral.DrawTrail(position, _direction, _attack.SourcePlayer.CharacterTint, Time.unscaledTime);
                }
                else if (_neutral) _neutral.Hide();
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


    }
}
