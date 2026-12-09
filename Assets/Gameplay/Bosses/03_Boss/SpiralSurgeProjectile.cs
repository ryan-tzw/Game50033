namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    public sealed class SpiralSurgeProjectile : MonoBehaviour
    {
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int StrikeHeadId = Shader.PropertyToID("_StrikeHead");
        private static readonly int EndingId = Shader.PropertyToID("_SparkEnding");

        [SerializeField] private LineRenderer bolt;
        [SerializeField] private TrailRenderer trail;

        private readonly HashSet<Player> _contacted = new();
        private Boss3Controller _owner;
        private MaterialPropertyBlock _trailProperties;
        private Material _impactMaterial;
        private Vector3 _wallInward;
        private Vector3 _direction;
        private float _speed;
        private float _radius;
        private int _damage;
        private float _remainingDistance;
        private bool _endsAtWall;
        private bool _impacting;
        private float _impactStartedAt;
        private uint _visualSeed;

        internal void Launch(Boss3Controller owner, Vector3 center, Vector3 direction, float speed, float widthScale)
        {
            _owner = owner;
            _direction = direction;
            _speed = speed;
            var tuning = owner.Tuning;
            _radius = tuning.spiralRadius * widthScale;
            _damage = tuning.spiralDamage;
            center = owner.ClampToArena(center, _radius);
            var toWall = owner.DistanceToArenaWall(center, direction, _radius, out _wallInward);
            var lifetimeDistance = speed * tuning.spiralLifetime;
            _endsAtWall = toWall <= lifetimeDistance;
            _remainingDistance = Mathf.Min(lifetimeDistance, toWall);
            _contacted.Clear();
            transform.SetPositionAndRotation(center, Quaternion.LookRotation(direction));
            _impacting = false;
            _visualSeed += (uint)GetInstanceID() | 1u;
            if (!_impactMaterial) _impactMaterial = bolt.sharedMaterial;
            _trailProperties ??= new MaterialPropertyBlock();
            _trailProperties.SetVector(CoreColorId, _impactMaterial.GetVector(CoreColorId));
            _trailProperties.SetVector(RimColorId, _impactMaterial.GetVector(GlowColorId));
            _trailProperties.SetVector(EndingId, new Vector4(0f, 0f, (_visualSeed & 65535u) / 1024f, 0f));
            // the head and wake share one shader. the head keeps a visible leading edge.
            bolt.sharedMaterial = trail.sharedMaterial;
            bolt.positionCount = 2;
            bolt.SetPosition(0, Vector3.back * (tuning.spiralBoltLength * 0.72f));
            bolt.SetPosition(1, Vector3.forward * (tuning.spiralBoltLength * 0.28f));
            var trailWidth = tuning.spiralTrailWidth * widthScale;
            bolt.widthMultiplier = trailWidth * 0.72f;
            _trailProperties.SetFloat(StrikeHeadId, 1f);
            bolt.SetPropertyBlock(_trailProperties);
            bolt.enabled = true;
            _trailProperties.SetFloat(StrikeHeadId, 0f);
            trail.SetPropertyBlock(_trailProperties);
            trail.time = tuning.spiralTrailDuration;
            trail.widthMultiplier = trailWidth;
            gameObject.SetActive(true);
            trail.Clear();
            trail.emitting = true;
        }

        private void OnDisable()
        {
            if (!trail) return;
            trail.emitting = false;
            trail.Clear();
        }

        private void Update()
        {
            if (_owner && _impacting && Time.time - _impactStartedAt >= trail.time)
                _owner.ReturnSpiralBolt(this);
        }

        private void BeginImpact(Vector3 contact, Vector3 inward = default)
        {
            if (!isActiveAndEnabled) return;
            _impacting = true;
            _impactStartedAt = Time.time;
            trail.emitting = false;
            bolt.enabled = false;
            _owner.PlayElectricalImpact(contact, _impactMaterial, _owner.Tuning.spiralBoltImpact, inward: inward);
        }

        private void FixedUpdate()
        {
            if (!_owner) return;
            if (!_owner.isActiveAndEnabled || _owner.IsDefeated)
            {
                _owner.ReturnSpiralBolt(this);
                return;
            }
            if (_impacting) return;
            if (_remainingDistance <= 0f)
            {
                FinishFlight();
                return;
            }

            var start = transform.position;
            var distance = Mathf.Min(_remainingDistance, _speed * Time.fixedDeltaTime);
            var targets = _owner.Targets;
            // a parry shield met before any body stops the bolt there, as a wall would.
            var parried = ParryShield.TryFindFirst(targets, start, start + _direction * distance, _radius,
                out var parrier, out var parryFraction, out var parryPoint);
            var reachable = parried ? parryFraction * distance : distance;
            // check the full step so overcharged bolts cannot skip past a combat capsule.
            while (true)
            {
                Player first = null;
                var firstDistance = float.PositiveInfinity;
                var firstCenter = Vector3.zero;
                for (var i = 0; i < targets.Count; i++)
                {
                    var player = targets[i];
                    if (!player || _contacted.Contains(player) || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                    player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var playerRadius);
                    bottom.y = start.y;
                    var offset = bottom - start;
                    var along = Vector3.Dot(offset, _direction);
                    var beside = Mathf.Max(0f, offset.sqrMagnitude - along * along);
                    var reach = _radius + playerRadius;
                    if (beside > reach * reach) continue;
                    var halfChord = Mathf.Sqrt(reach * reach - beside);
                    var entry = Mathf.Max(0f, along - halfChord);
                    if (along + halfChord < 0f || entry > reachable || entry >= firstDistance) continue;
                    first = player;
                    firstDistance = entry;
                    firstCenter = bottom;
                }

                if (first == null) break;
                _contacted.Add(first);
                if (!first.Health.TryTakeDamage(_damage, -_direction, _owner)) continue;
                var center = start + _direction * firstDistance;
                BeginImpact(Vector3.MoveTowards(center, firstCenter, _radius));
                return;
            }

            if (parried)
            {
                parrier.Abilities.ParryAt(parryPoint);
                transform.position = start + _direction * reachable;
                BeginImpact(parryPoint);
                return;
            }

            transform.position = start + _direction * distance;
            _remainingDistance -= distance;
            if (_remainingDistance <= 0f) FinishFlight();
        }

        private void FinishFlight()
        {
            if (!_endsAtWall)
            {
                _owner.ReturnSpiralBolt(this);
                return;
            }

            BeginImpact(transform.position - _wallInward * _radius, _wallInward.normalized);
        }
    }
}
