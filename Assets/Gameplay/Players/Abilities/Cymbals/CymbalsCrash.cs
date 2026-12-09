namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    // the area is the triangle prism plus the combo's damage circle at its tip, so a target where the
    // cymbals land is hit even though the triangle is a point there.
    // encore repeats immediately while the original slam's prism is still active.
    internal sealed class CymbalsCrash : IAttackReplay
    {
        private readonly Player _owner;
        private readonly MeshCollider _volume;
        private readonly Vector3 _tip, _direction, _left, _right;
        private readonly Quaternion _rotation;
        private readonly float _length, _width, _height, _damage, _radius;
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
            _length = settings.length;
            _width = settings.width;
            _height = combo.hitColumnHeight;
            _damage = settings.damage;
            _radius = combo.hitRadius;
            // the same column the combo's damage check uses: feet to hitColumnHeight.
            _circleBottom = tip + Vector3.up * _radius;
            _circleTop = _circleBottom + Vector3.up * Mathf.Max(0f, _height - 2f * _radius);
            _hitMask = combo.hitMask;
            _hitEffect = combo.hitEffect;
            settings.GetTriangle(tip, direction, out _left, out _right);
        }

        public void PresentAmplification(ResonanceVisualTuning visuals) =>
            ResonanceActivationVisual.PlayArea(visuals, _tip, _direction, Mathf.Max(_length, _width), amplification: true, left: _left, right: _right);

        public void Replay(float damageMultiplier, ResonanceVisualTuning visuals, bool reprise, Color fieldTint)
        {
            if (_owner == null || _volume == null || !_volume.enabled) return;
            if (_owner.Abilities is CymbalsAbilities voice) voice.PlayReplayEcho();
            ResonanceActivationVisual.PlayArea(visuals, _tip, _direction, Mathf.Max(_length, _width), amplification: false, reprise: reprise, left: _left, right: _right);
            ResonanceActivationVisual.Reconstruct(visuals, _tip, _direction, _width * .5f, fieldTint, reprise);
            if (_owner.Session?.Debug is { ShowHitboxes: true, ShowReverberationAreas: true } debug)
            {
                // replay places the existing collider at the stored impact pose.
                var scale = _volume.transform.lossyScale;
                var left = _tip + _rotation * Vector3.Scale(new Vector3(-_width * 0.5f, 0f, _length), scale);
                var right = _tip + _rotation * Vector3.Scale(new Vector3(_width * 0.5f, 0f, _length), scale);
                var height = _rotation * Vector3.Scale(Vector3.up * _height, scale);
                debug.RecordAttack(DebugAttackSnapshot.Triangle(_tip, left, right, height, reverberation: true));
                debug.RecordAttack(DebugAttackSnapshot.Capsule(_circleBottom, _circleTop, _radius, reverberation: true));
            }
            var colliders = new Collider[64];
            Resolve(damageMultiplier, colliders, Collect(colliders), new HashSet<IHittable>());
        }

        internal int Collect(Collider[] colliders)
        {
            var center = _tip + _direction * (_length * 0.5f) + Vector3.up * (_height * 0.5f);
            var extents = new Vector3(_width * 0.5f, _height * 0.5f, _length * 0.5f);
            var count = Physics.OverlapBoxNonAlloc(center, extents, colliders, _rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);

            // add bodies in the tip circle that the triangle's box missed.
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

        internal void RecordCircle(DebugState debug) =>
            debug.RecordAttack(DebugAttackSnapshot.Capsule(_circleBottom, _circleTop, _radius));

        // returns whether any target took damage.
        internal bool Resolve(float damageMultiplier, Collider[] colliders, int count, HashSet<IHittable> hitTargets,
            CymbalsAbilities live = null)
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

                // non-convex meshes retain the ground triangle's centre-point fallback.
                var nonConvex = candidate is MeshCollider { convex: false };
                var overlaps = _inCircle.Contains(candidate) || (nonConvex ? Contains(candidate.bounds.center)
                    : Physics.ComputePenetration(_volume, _tip, _rotation,
                        candidate, candidate.transform.position, candidate.transform.rotation, out _, out _));
                if (!overlaps) continue;

                hitTargets.Add(target);
                var landed = target.TakeHit(HitInfo.FromResonatingAttack(_owner.gameObject, damage, _direction, _damage,
                    isReplay: !liveImpact));
                landedAny |= landed > 0f;
                if (_owner == null || liveImpact && (live == null || !live.isActiveAndEnabled || _owner.Health.IsDowned)) return landedAny;
                if (_hitEffect != null && landed > 0f)
                {
                    var point = _tip + _direction * (_length * 0.4f);
                    var contact = nonConvex ? candidate.bounds.ClosestPoint(point) : candidate.ClosestPoint(point);
                    _hitEffect.Play(new HitEffectRequest(contact, _direction, landed, hitType));
                }
            }
            return landedAny;
        }

        private bool Contains(Vector3 point)
        {
            static float Side(Vector3 p, Vector3 from, Vector3 to) => (to.x - from.x) * (p.z - from.z) - (to.z - from.z) * (p.x - from.x);
            var a = Side(point, _tip, _left);
            var b = Side(point, _left, _right);
            var c = Side(point, _right, _tip);
            return !((a < 0f || b < 0f || c < 0f) && (a > 0f || b > 0f || c > 0f));
        }
    }
}
