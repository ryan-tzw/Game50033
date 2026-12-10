namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using Game50033.Examples;

    [DisallowMultipleComponent]
    public sealed class SustainField : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float radius = 1f;
        [SerializeField, Min(0f)] private float damagePerTick = 14f;
        [SerializeField, Min(0.01f)] private float tickInterval = 0.5f;
        [SerializeField, Min(0.01f)] private float duration = 3f;
        [SerializeField, Min(.01f)] private float debuffDuration = 3f;
        [SerializeField] private LayerMask hitMask = ~0;
        private ResonanceActivationVisual _visual;
        private ResonanceVisualTuning _visuals;
        private ReverberationFieldShape _shape;
        private Vector3[] _edges;
        private float _reach;
        private readonly HashSet<IHittable> _overlapping = new();
        private Collider[] _overlaps = new Collider[16];
        private GameManager _flow;
        private float _damageStrength;
        private ResonanceHitSource _hitSource;
        private float _expiresAt;
        private bool _finished;

        public Player Creator { get; private set; }
        public Player SourcePlayer { get; private set; }
        public float RemainingLifetime =>
            ReferenceEquals(SourcePlayer, null) ? 0f : Mathf.Max(0f, _expiresAt - Time.time);

        private void Awake()
        {
            SetVisualActive(false);
        }

        public void Initialize(Player creator, Player resonator, float strength = 1f, ResonanceVisualTuning visuals = null)
        {
            Initialize(creator, resonator, strength, visuals, 1f, new ReverberationFieldShape
            {
                kind = ReverberationFieldShapeKind.Circle,
                outerRadius = radius * strength,
                stretchFactor = 1f
            });
        }

        internal void Initialize(Player creator, Player resonator, float strength, ResonanceVisualTuning visuals,
            float damageMultiplier, ReverberationFieldShape footprint, Vector3[] edges = null, ResonanceHitSource hitSource = null)
        {
            if (creator == null)
            {
                throw new ArgumentNullException(nameof(creator));
            }

            if (resonator == null)
            {
                throw new ArgumentNullException(nameof(resonator));
            }

            if (float.IsNaN(strength) || float.IsInfinity(strength) || strength <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(strength));
            }

            // Prevent reuse even after Unity destroys the source player.
            if (!ReferenceEquals(SourcePlayer, null))
            {
                throw new InvalidOperationException("A Sustain field can only be initialized once.");
            }

            _visuals = visuals;
            _flow = FindFirstObjectByType<GameManager>();
            _hitSource = hitSource;
            Creator = creator;
            SourcePlayer = resonator;
            _shape = footprint;
            _edges = edges ?? ReverberationOverlap.BuildEdges(footprint, out _, out _);
            foreach (var edge in _edges) _reach = Mathf.Max(_reach, edge.sqrMagnitude);
            _reach = Mathf.Sqrt(_reach);
            _damageStrength = strength * damageMultiplier;
            _expiresAt = Time.time + Mathf.Max(0.01f, duration);

            _visual = ResonanceActivationVisual.StandingWave(transform.position, visuals, _shape, _edges, _reach, duration,
                damageMultiplier > 1f, creator.CharacterTint);
            if (_flow) _flow.EncounterReset += End;
            SetVisualActive(true);
            ApplyDebuffs();
        }

        private void OnEnable()
        {
            if (ReferenceEquals(SourcePlayer, null) || _finished)
            {
                return;
            }

            SetVisualActive(Time.time < _expiresAt);
        }

        private void OnDisable()
        {
            SetVisualActive(false);
        }

        private void Update()
        {
            if (ReferenceEquals(SourcePlayer, null) || _finished)
            {
                return;
            }

            if (SourcePlayer == null || _flow != null && _flow.IsShowingResults || Time.time >= _expiresAt)
            {
                Finish(SourcePlayer != null && !(_flow != null && _flow.IsShowingResults) && Time.time >= _expiresAt);
                return;
            }

            ApplyDebuffs();
        }

        private void ApplyDebuffs()
        {
            if (_reach <= 0f || damagePerTick <= 0f || (_flow != null && _flow.IsShowingResults)) return;
            _overlapping.Clear();
            var centre = transform.position;
            if (SourcePlayer.Session?.Debug.ShowHitboxes == true)
                SourcePlayer.Session.Debug.RecordAttack(DebugFootprint(centre));

            int count;
            while ((count = Physics.OverlapBoxNonAlloc(centre, Vector3.one * _reach, _overlaps,
                Quaternion.identity, hitMask, QueryTriggerInteraction.Ignore)) == _overlaps.Length)
                Array.Resize(ref _overlaps, _overlaps.Length * 2);

            for (int i = 0; i < count; i++)
            {
                var hit = _overlaps[i];
                var target = hit.GetComponentInParent<IHittable>();
                if (target is not Behaviour owner || !owner.isActiveAndEnabled || _overlapping.Contains(target)
                    || owner is BossHealth boss && (boss.IsDead || !boss.AcceptsHits)
                    || !ReverberationOverlap.OverlapsGroundCollider(_edges, centre, hit)) continue;
                _overlapping.Add(target);

                var direction = hit.bounds.center - centre;
                direction.y = 0f;
                var debuff = owner.GetComponent<SustainDebuff>();
                if (debuff == null) debuff = owner.gameObject.AddComponent<SustainDebuff>();
                debuff.Refresh(target, owner, hit.transform, hit.transform.InverseTransformPoint(hit.bounds.center),
                    SourcePlayer, direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward,
                    _damageStrength, damagePerTick, tickInterval, debuffDuration, _visuals, _flow, this, _hitSource);
            }
        }

        internal void PulseTick()
        {
            if (!_finished && _visual) _visual.PulseTick();
        }

        private DebugAttackSnapshot DebugFootprint(Vector3 centre)
        {
            var direction = new Vector3(_shape.direction.x, 0f, _shape.direction.y);
            if (direction.sqrMagnitude < .0001f) direction = Vector3.forward;
            if (_shape.kind == ReverberationFieldShapeKind.Capsule)
            {
                var half = direction.normalized * _shape.halfLength;
                return DebugAttackSnapshot.Capsule(centre - half, centre + half, _shape.outerRadius,
                    live: true, reverberation: true);
            }
            var stretch = new Vector3(_shape.stretchAxis.x, 0f, _shape.stretchAxis.y);
            if (stretch.sqrMagnitude < .0001f) stretch = Vector3.forward;
            var sweep = _shape.kind == ReverberationFieldShapeKind.AnnularSector ? _shape.sweepAngle : 360f;
            return new DebugAttackSnapshot(centre, direction.normalized, _shape.innerRadius, _shape.outerRadius,
                sweep, stretch.normalized, Mathf.Max(1f, _shape.stretchFactor), live: true, reverberation: true);
        }

        private void End() => Finish(false);

        private void Finish(bool expired)
        {
            _finished = true;
            if (_visual) _visual.FinishStanding(expired);
            _visual = null;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_flow) _flow.EncounterReset -= End;
            if (_visual) _visual.FinishStanding(false);
        }

        private void SetVisualActive(bool active)
        {
            if (_visual) _visual.SetStandingVisible(active);
        }
    }
}
