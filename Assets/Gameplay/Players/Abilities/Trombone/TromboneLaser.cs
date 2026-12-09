namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;

    internal sealed class TromboneLaser : MonoBehaviour
    {
        private readonly LineRenderer[] _layers = new LineRenderer[3];
        private LineRenderer _impact;
        private Vector3 _start, _end, _right, _up;
        private Color _tint;
        private float _born, _duration, _width, _pressure;
        private bool _hitTerrain;

        internal static float ResolvePath(Vector3 origin, Vector3 direction, float range, float radius, LayerMask layers,
            out RaycastHit[] sweep, out Collider[] initial, out bool hitTerrain)
        {
            var mask = InvisibleWall.ExcludeFrom(layers);
            initial = Physics.OverlapSphere(origin, radius, mask, QueryTriggerInteraction.Ignore);
            sweep = Physics.SphereCastAll(origin, radius, direction, range, mask, QueryTriggerInteraction.Ignore);
            float length = range;
            hitTerrain = false;
            foreach (var collider in initial)
            {
                if (!Blocks(collider, origin.y)) continue;
                // Ignore floor surfaces even when the beam's radius crosses the floor plane.
                var delta = collider.ClosestPoint(origin) - origin;
                if (delta == Vector3.zero || Vector3.Dot(delta, direction) > .0001f)
                {
                    length = 0f;
                    hitTerrain = true;
                }
            }
            foreach (var hit in sweep)
            {
                if (!Blocks(hit.collider, origin.y) || hit.distance <= 0f || hit.distance > length
                    || Mathf.Abs(hit.normal.y) > .8f) continue;
                length = hit.distance;
                hitTerrain = true;
            }
            return length;
        }

        private static bool Blocks(Collider collider, float height) => collider != null
            && collider.bounds.max.y > height + .01f && collider.gameObject.layer != LayerMask.NameToLayer("Floor")
            && collider.GetComponentInParent<Player>() == null && collider.GetComponentInParent<IHittable>() == null;

        internal static Vector3? Fire(Player source, TromboneTuning tuning, Vector3 origin, Vector3 direction, float length,
            float width, float damage, float pressure, bool replay, bool hitTerrain, RaycastHit[] sweep, Collider[] initial)
        {
            float radius = width * .5f;
            var end = origin + direction * length;
            if (replay)
                initial = Physics.OverlapCapsule(origin, end, radius, InvisibleWall.ExcludeFrom(tuning.special.projectile.collisionMask),
                    QueryTriggerInteraction.Ignore);

            source.Session?.Debug.RecordAttack(DebugAttackSnapshot.Capsule(origin, end, radius, reverberation: replay));
            var targets = new HashSet<IHittable>();
            Vector3? firstHit = null;
            if (sweep != null)
            {
                Array.Sort(sweep, (a, b) => a.distance.CompareTo(b.distance));
                Array.Sort(initial, (a, b) => a.bounds.SqrDistance(origin).CompareTo(b.bounds.SqrDistance(origin)));
            }
            foreach (var collider in initial)
                Apply(collider, origin);
            if (sweep != null)
                foreach (var hit in sweep)
                    if (hit.distance <= length) Apply(hit.collider, origin + direction * hit.distance);

            var go = new GameObject(replay ? "Trombone Reprise laser" : "Trombone laser")
            {
                layer = LayerMask.NameToLayer("PixelWorldVFX")
            };
            go.transform.position = origin;
            var effect = go.AddComponent<TromboneLaser>();
            var tint = replay ? tuning.presentation.resonatingColor : source.CharacterTint;
            effect.Present(tuning.presentation.effectMaterial, origin, end, direction, width, pressure, tuning.special.beamVisualDuration,
                tint, hitTerrain);
            return firstHit;

            void Apply(Collider collider, Vector3 point)
            {
                if (!collider || collider.GetComponentInParent<Player>() != null) return;
                var target = collider.GetComponentInParent<IHittable>();
                if (target == null || target is Behaviour owner && !owner.isActiveAndEnabled || !targets.Add(target)) return;
                var contact = collider.ClosestPoint(point);
                var hit = new HitInfo(source.gameObject, damage, direction, replay ? damage : 0f,
                    replay ? ResonanceHitKind.Replay : ResonanceHitKind.None);
                var targetCentre = target is Component component ? component.transform.position : collider.bounds.center;
                var landed = target.TakeHit(hit);
                if (landed <= 0f) return;
                firstHit ??= targetCentre;
                if (tuning.hitEffect != null)
                    tuning.hitEffect.Play(new HitEffectRequest(contact, direction, landed,
                        replay ? HitEffectRequest.Type.Resonance : HitEffectRequest.Type.Big));
            }
        }

        private void Present(Material material, Vector3 origin, Vector3 end, Vector3 direction, float width,
            float pressure, float duration, Color tint, bool hitTerrain)
        {
            _start = origin;
            _end = end;
            _width = width;
            _born = Time.time;
            _duration = Mathf.Max(.01f, duration);
            _pressure = pressure;
            _tint = tint;
            _right = Vector3.Cross(direction, Vector3.up).normalized;
            _up = Vector3.up;
            _hitTerrain = hitTerrain;
            for (int i = 0; i < _layers.Length; i++)
                _layers[i] = CreateLine(material, 21, i);
            if (hitTerrain)
            {
                _impact = CreateLine(material, 28, 3);
                _impact.loop = true;
            }
            Update();
        }

        private LineRenderer CreateLine(Material material, int points, int order)
        {
            var child = new GameObject("Laser energy") { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = points;
            line.numCapVertices = 8;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = order + 10;
            return line;
        }

        private void Update()
        {
            float age = Time.time - _born;
            float t = age / _duration;
            if (t >= 1f) { Destroy(gameObject); return; }
            float fade = Mathf.Pow(1f - t, 1.5f);
            for (int layer = 0; layer < _layers.Length; layer++)
            {
                var line = _layers[layer];
                float thickness = layer switch { 0 => 1f, 1 => .64f, _ => .33f + .13f * _pressure };
                var color = Color.Lerp(_tint, Color.white, layer * .22f);
                color.a = fade * (layer == 0 ? .25f : layer == 1 ? .62f : 1f);
                line.startColor = line.endColor = color;
                line.widthMultiplier = _width * thickness * Mathf.Lerp(1f, .13f, t * t);
                for (int i = 0; i < line.positionCount; i++)
                {
                    float u = (float)i / (line.positionCount - 1);
                    var jitter = layer < 2 ? _right * (Mathf.Sin(u * 63f - age * 62f + layer) * .042f
                        * _width * Mathf.Sin(u * Mathf.PI)) : Vector3.zero;
                    line.SetPosition(i, Vector3.Lerp(_start, _end, u) + jitter);
                }
            }
            if (!_hitTerrain) return;
            var impactColor = Color.Lerp(_tint, Color.white, .25f);
            impactColor.a = fade * .8f;
            _impact.startColor = _impact.endColor = impactColor;
            _impact.widthMultiplier = Mathf.Lerp(.06f, .015f, t);
            for (int i = 0; i < _impact.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / _impact.positionCount;
                _impact.SetPosition(i, _end + (_right * Mathf.Cos(a) + _up * Mathf.Sin(a))
                    * (_width * Mathf.Lerp(.25f, .9f, t)));
            }
        }

        internal sealed class LaserReplay : IAttackReplay
        {
            private readonly Player _source;
            private readonly TromboneTuning _tuning;
            private readonly Vector3 _origin, _direction;
            private readonly float _length, _width, _damage, _pressure;
            private readonly bool _hitTerrain;
            private readonly Scene _scene;

            internal LaserReplay(Player source, TromboneTuning tuning, Vector3 origin, Vector3 direction,
                float length, float width, float damage, float pressure, bool hitTerrain)
            {
                _source = source;
                _tuning = tuning;
                _origin = origin;
                _direction = direction;
                _length = length;
                _width = width;
                _damage = damage;
                _pressure = pressure;
                _hitTerrain = hitTerrain;
                _scene = SceneManager.GetActiveScene();
            }

            public void Replay(float multiplier, ResonanceVisualTuning visuals, bool reprise, Color fieldTint)
            {
                if (!_source || !_source.isActiveAndEnabled || !_source.HasActiveInput || SceneManager.GetActiveScene() != _scene) return;
                if (_source.Abilities is TromboneAbilities abilities) abilities.PlayLaserRelease(replay: true);
                ResonanceActivationVisual.PlayLaser(visuals, _origin, _direction, _length, _width,
                    _tuning.special.beamVisualDuration, _source.CharacterTint);
                ResonanceActivationVisual.Reconstruct(visuals, _origin, _direction, _width * 3f, fieldTint, reprise);
                Fire(_source, _tuning, _origin, _direction, _length, _width, _damage * multiplier,
                    _pressure, true, _hitTerrain, null, null);
            }
        }
    }
}
