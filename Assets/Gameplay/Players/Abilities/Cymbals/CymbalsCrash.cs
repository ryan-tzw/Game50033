namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    // the area is the cone volume plus the combo's damage circle at its tip, so a target where the
    // cymbals land is hit even though the cone is a point there.
    // encore repeats immediately while the original slam's prism is still active.
    internal sealed class CymbalsCrash : IAttackReplay
    {
        private readonly Player _owner;
        private readonly MeshCollider _volume;
        private readonly Vector3 _tip, _direction;
        private readonly Quaternion _rotation;
        private readonly float _reach, _halfAngle, _width, _height, _damage, _radius;
        private readonly Vector3 _circleBottom, _circleTop;
        private readonly HashSet<Collider> _inCircle = new();
        private readonly Collider[] _circleBuffer = new Collider[32];
        private readonly LayerMask _hitMask;
        private readonly HitEffect _hitEffect;

        internal CymbalsCrash(Player owner, MeshCollider volume, Vector3 tip, Vector3 direction,
            Quaternion rotation, CymbalsTuning.CrashSettings settings, CymbalsTuning.ComboSettings combo)
        {
            _owner = owner;
            _volume = volume;
            _tip = tip;
            _direction = direction;
            _rotation = rotation;
            _reach = settings.Reach;
            _halfAngle = settings.HalfAngle;
            _width = settings.width;
            _height = combo.hitColumnHeight;
            _damage = settings.damage;
            _radius = combo.hitRadius;
            // the same column the combo's damage check uses: feet to hitColumnHeight.
            _circleBottom = tip + Vector3.up * _radius;
            _circleTop = _circleBottom + Vector3.up * Mathf.Max(0f, _height - 2f * _radius);
            _hitMask = combo.hitMask;
            _hitEffect = combo.hitEffect;
        }

        public void PresentAmpIgnition(ResonanceVisualTuning visuals) =>
            ResonanceActivationVisual.Ignite(visuals, _tip + Vector3.up * .08f, _direction, _width * .35f);

        public void Replay(float damageMultiplier, ResonanceVisualTuning visuals, bool reprise, Color fieldTint, ResonanceHitSource hitSource)
        {
            if (_owner == null || _volume == null || !_volume.enabled) return;
            if (_owner.Abilities is CymbalsAbilities voice) voice.PlayReplayEcho();
            ResonanceActivationVisual.Reconstruct(visuals, _tip, _direction, _width * .5f, fieldTint, reprise);
            if (_owner.Session?.Debug is { ShowHitboxes: true, ShowReverberationAreas: true } debug)
                RecordArea(debug, reverberation: true);
            var colliders = new Collider[64];
            Resolve(damageMultiplier, colliders, Collect(colliders), new HashSet<IHittable>(), hitSource);
        }

        internal int Collect(Collider[] colliders)
        {
            var center = _tip + _direction * (_reach * 0.5f) + Vector3.up * (_height * 0.5f);
            var extents = new Vector3(_width * 0.5f, _height * 0.5f, _reach * 0.5f);
            var count = Physics.OverlapBoxNonAlloc(center, extents, colliders, _rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);

            // add bodies in the tip circle that the cone's box missed.
            _inCircle.Clear();
            var circleCount = Physics.OverlapCapsuleNonAlloc(_circleBottom, _circleTop, _radius, _circleBuffer,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (var i = 0; i < circleCount; i++)
            {
                var candidate = _circleBuffer[i];
                _inCircle.Add(candidate);
                if (count < colliders.Length && System.Array.IndexOf(colliders, candidate, 0, count) < 0)
                    colliders[count++] = candidate;
            }
            return count;
        }

        internal void RecordArea(DebugState debug, bool reverberation = false)
        {
            debug.RecordAttack(new DebugAttackSnapshot(_tip, _direction, 0f, _reach,
                _halfAngle * (2f * Mathf.Rad2Deg), Vector3.forward, 1f, reverberation: reverberation));
            debug.RecordAttack(DebugAttackSnapshot.Capsule(_circleBottom, _circleTop, _radius,
                reverberation: reverberation));
        }

        // returns whether any target took damage.
        internal bool Resolve(float damageMultiplier, Collider[] colliders, int count, HashSet<IHittable> hitTargets,
            ResonanceHitSource hitSource, CymbalsAbilities live = null)
        {
            var landedAny = false;
            var liveImpact = live != null;
            var damage = _damage * damageMultiplier;
            var resonated = !liveImpact || damageMultiplier > 1f;
            var hitType = resonated ? HitEffectRequest.Type.Resonance : HitEffectRequest.Type.Big;
            //var hitType = liveImpact ? HitEffectRequest.Type.Big : HitEffectRequest.Type.Resonance;
            for (var i = 0; i < count; i++)
            {
                var candidate = colliders[i];
                if (candidate == null || candidate.isTrigger || !candidate.enabled
                    || (_hitMask.value & (1 << candidate.gameObject.layer)) == 0
                    || candidate.GetComponentInParent<Player>() != null) continue;
                var target = candidate.GetComponentInParent<IHittable>();
                if (target == null || hitTargets.Contains(target)
                    || target is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;

                // non-convex meshes retain the ground cone's centre-point fallback.
                var nonConvex = candidate is MeshCollider { convex: false };
                var overlaps = _inCircle.Contains(candidate) || (nonConvex ? Contains(candidate.bounds.center)
                    : Physics.ComputePenetration(_volume, _tip, _rotation,
                        candidate, candidate.transform.position, candidate.transform.rotation, out _, out _));
                if (!overlaps) continue;

                hitTargets.Add(target);
                var landed = target.TakeHit(HitInfo.FromResonatingAttack(_owner.gameObject, damage, _direction, _damage,
                    isReplay: !liveImpact, resonanceSource: hitSource));
                landedAny |= landed > 0f;
                if (_owner == null || liveImpact && (live == null || !live.isActiveAndEnabled || _owner.Health.IsDowned)) return landedAny;
                if (_hitEffect != null && landed > 0f)
                {
                    var point = _tip + _direction * (_reach * 0.4f);
                    var contact = nonConvex ? candidate.bounds.ClosestPoint(point) : candidate.ClosestPoint(point);
                    _hitEffect.Play(new HitEffectRequest(contact, _direction, landed, hitType));
                }
            }
            return landedAny;
        }

        private bool Contains(Vector3 point)
        {
            var local = Quaternion.Inverse(_rotation) * (point - _tip);
            var angle = Mathf.Atan2(local.x, local.z);
            if (Mathf.Abs(angle) > _halfAngle) return false;

            // Test against the same outer chord as the faceted collider.
            var step = 2f * _halfAngle / CymbalsTuning.CrashSettings.ArcSegments;
            var segment = Mathf.Floor((angle + _halfAngle) / step);
            var middle = (segment + 0.5f) * step - _halfAngle;
            return new Vector2(local.x, local.z).magnitude * Mathf.Cos(angle - middle)
                <= _reach * Mathf.Cos(step * 0.5f);
        }
    }
}
