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
        [SerializeField, Min(0f)] private float damagePerTick = 0.25f;
        [SerializeField, Min(0.01f)] private float tickInterval = 0.5f;
        [SerializeField, Min(0.01f)] private float duration = 3f;
        [SerializeField] private LayerMask hitMask = ~0;
        // Previous visual reference
        /*
        [Tooltip("Optional child GameObject displaying the lingering damage area.")]
        [SerializeField] private GameObject visualRoot;
        */
        [SerializeField] private ReverberationEnergyField energyFieldPrefab;

        private ReverberationEnergyField _visual;
        private ReverberationReceptor _marker;
        private ResonanceVisualTuning _visuals;
        private readonly HashSet<IHittable> _hitThisTick = new();
        private float _strength;
        private float _expiresAt;
        private float _nextTickAt;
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
            Creator = creator;
            SourcePlayer = resonator;
            _strength = strength;
            _expiresAt = Time.time + Mathf.Max(0.01f, duration);
            _nextTickAt = Time.time + Mathf.Max(0.01f, tickInterval);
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
                    _visual.GetSpawnAnimation(Time.time, 0f), _expiresAt);
                // unified mode: the aura already shows the damaging area
                if (visuals == null || !visuals.UnifiedEnabled)
                {
                    _marker = ReverberationReceptor.Create(transform, visuals, ReverberationGlyph.Sustain, ground,
                        radius * _strength, _expiresAt, true);
                }
            }
            SetVisualActive(true);
        }

        private void OnEnable()
        {
            if (ReferenceEquals(SourcePlayer, null) || _finished)
            {
                return;
            }

            _nextTickAt = Time.time + Mathf.Max(0.01f, tickInterval);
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

            if (SourcePlayer == null || Time.time >= _expiresAt)
            {
                _finished = true;
                SetVisualActive(false);
                Destroy(gameObject);
                return;
            }

            if (Time.time < _nextTickAt)
            {
                return;
            }

            _nextTickAt = Time.time + Mathf.Max(0.01f, tickInterval);
            ApplyDamageTick();
        }

        private void ApplyDamageTick()
        {
            if (damagePerTick <= 0f)
            {
                return;
            }

            var attacker = SourcePlayer.gameObject;
            _hitThisTick.Clear();
            var centre = transform.position;
            var damageRadius = radius * _strength;
            SourcePlayer.Session?.Debug.RecordAttack(
                DebugAttackSnapshot.Capsule(centre, centre, damageRadius, reverberation: true));
            var hits = Physics.OverlapSphere(
                centre,
                damageRadius,
                hitMask,
                QueryTriggerInteraction.Ignore);

            foreach (var hit in hits)
            {
                if (hit == null)
                {
                    continue;
                }

                var target = hit.GetComponentInParent<IHittable>();

                if (target == null || !_hitThisTick.Add(target))
                {
                    continue;
                }

                var direction = hit.bounds.center - transform.position;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
                var dealt = damagePerTick * _strength;
                var landed = target.TakeHit(new HitInfo(attacker, dealt, direction, resonanceDamage: dealt, resonanceKind: ResonanceHitKind.SustainField));
                _visuals?.PlayDamage(hit.bounds.center, direction, landed);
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

        // Previous sustain visual
        /*
        private void SetVisualActive(bool active)
        {
            if (visualRoot != null && visualRoot != gameObject && visualRoot.transform.IsChildOf(transform))
            {
                visualRoot.SetActive(active);
            }
        }
        */

    }
}
