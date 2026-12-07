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
        // Previous visual reference
        [SerializeField] private ReverberationEnergyField energyFieldPrefab;

        private ReverberationEnergyField _visual;
        private ReverberationReceptor _marker;
        private ResonanceVisualTuning _visuals;
        private readonly HashSet<IHittable> _overlapping = new();
        private Collider[] _overlaps = new Collider[16];
        private GameManager _flow;
        private float _strength;
        private float _damageStrength;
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
            Initialize(creator, resonator, strength, visuals, 1f);
        }

        internal void Initialize(Player creator, Player resonator, float strength, ResonanceVisualTuning visuals,
            float damageMultiplier)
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
            Creator = creator;
            SourcePlayer = resonator;
            _strength = strength;
            _damageStrength = strength * damageMultiplier;
            _expiresAt = Time.time + Mathf.Max(0.01f, duration);

            if (energyFieldPrefab != null)
            {
                var ground = transform.position;
                ground.y = 0f;
                _visual = Instantiate(energyFieldPrefab, ground, Quaternion.identity);
                _visual.transform.SetParent(transform, true);
                _visual.SetShape(new ReverberationFieldShape
                {
                    kind = ReverberationFieldShapeKind.Circle,
                    outerRadius = radius * _strength,
                    stretchFactor = 1f
                });
                // activated sustain is gold so it does not read as an unused REV
                var color = visuals != null ? visuals.sustain.fieldColor : creator.CharacterTint;
                var background = visuals != null ? visuals.sustain.backgroundColor : Color.Lerp(Color.black, color, 0.35f);
                _visual.ConfigureGameplayAppearance(color, background, Camera.main,
                    _visual.GetSpawnAnimation(Time.time, 0f), _expiresAt, damageMultiplier > 1f ? 1.3f : 1f);
                // unified mode: the aura already shows the damaging area
                if (visuals == null || !visuals.UnifiedEnabled)
                {
                    _marker = ReverberationReceptor.Create(transform, visuals, ReverberationGlyph.Sustain, ground,
                        radius * _strength, _expiresAt, true);
                }
            }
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
                _finished = true;
                SetVisualActive(false);
                Destroy(gameObject);
                return;
            }

            ApplyDebuffs();
        }

        private void ApplyDebuffs()
        {
            if (damagePerTick <= 0f || (_flow != null && _flow.IsShowingResults)) return;
            _overlapping.Clear();
            var centre = transform.position;
            var damageRadius = radius * _strength;
            if (SourcePlayer.Session?.Debug.ShowHitboxes == true)
                SourcePlayer.Session.Debug.RecordAttack(DebugAttackSnapshot.Capsule(centre, centre, damageRadius,
                    live: true, reverberation: true));

            int count;
            while ((count = Physics.OverlapSphereNonAlloc(centre, damageRadius, _overlaps, hitMask,
                QueryTriggerInteraction.Ignore)) == _overlaps.Length)
                Array.Resize(ref _overlaps, _overlaps.Length * 2);

            for (int i = 0; i < count; i++)
            {
                var hit = _overlaps[i];
                var target = hit.GetComponentInParent<IHittable>();
                if (target is not Behaviour owner || !owner.isActiveAndEnabled || !_overlapping.Add(target)
                    || owner is BossHealth boss && (boss.IsDead || !boss.AcceptsHits)) continue;

                var direction = hit.bounds.center - centre;
                direction.y = 0f;
                var debuff = owner.GetComponent<SustainDebuff>();
                if (debuff == null) debuff = owner.gameObject.AddComponent<SustainDebuff>();
                debuff.Refresh(target, owner, hit.transform, hit.transform.InverseTransformPoint(hit.bounds.center),
                    SourcePlayer, direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward,
                    _damageStrength, damagePerTick, tickInterval, debuffDuration, _visuals, _flow, GetInstanceID());
            }
        }

        private void SetVisualActive(bool active)
        {
            if (_visual != null)
            {
                _visual.gameObject.SetActive(active);
            }
            if (_marker != null)
            {
                _marker.gameObject.SetActive(active);
            }
        }

    }
}
