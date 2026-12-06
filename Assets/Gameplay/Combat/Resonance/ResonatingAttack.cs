namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class ResonatingAttack : MonoBehaviour
    {
        [Tooltip("The attack collider on this GameObject, it's active only during its hit window.")]
        [SerializeField] private Collider hitVolume;
        [Tooltip("Only REVs matching one of these effect glyphs can be activated")]
        [SerializeField] private ReverberationEffect[] compatibleEffects = Array.Empty<ReverberationEffect>();
        [Tooltip("Accept all five standard REV glyphs regardless of asset reference. Does not make the attack RES-ready")]
        [SerializeField] private bool acceptsAllStandardEffects;

        private int _collisionMask = Physics.AllLayers;
        private bool _areaActive;
        private bool _carriesSustain;
        private readonly List<ResonanceActivation> _pendingSustain = new();
        internal bool HasPendingSustain => _pendingSustain.Count > 0;
        internal bool CarriesSustain => _carriesSustain;
        // set by the owner when this attack also leaves a REV, only used for visuals
        internal bool GeneratesReverberation { get; set; }

        // only live ranged projectiles opt in, replays never copy this
        internal void EnableSustainDelivery() => _carriesSustain = true;

        internal bool TryCarrySustain(in ResonanceActivation activation)
        {
            if (!_carriesSustain || !IsReady) return false;
            _pendingSustain.Add(activation);
            GetComponent<ResonanceAttackAccent>()?.PulseCarry();
            return true;
        }

        internal void ResolveSustain(Vector3 impact, bool enemyImpact)
        {
            if (_pendingSustain.Count == 0) return;
            // clear first, damage callbacks can disable or destroy this projectile
            var pending = _pendingSustain.ToArray();
            _pendingSustain.Clear();
            impact.y = 0f;
            foreach (var original in pending)
            {
                if (!isActiveAndEnabled || SourcePlayer == null || !SourcePlayer.isActiveAndEnabled
                    || !SourcePlayer.HasActiveInput) break;
                if (original.Creator == null) continue;
                var delivered = new ResonanceActivation(in original, enemyImpact ? impact : original.Position);
                if (delivered.Effect is SustainEffect sustain)
                    sustain.Deploy(in delivered, enemyImpact ? "enemy impact" : "natural miss fallback");
            }
        }

        internal void DiscardSustain() => _pendingSustain.Clear();
        private void OnDisable() => DiscardSustain();

        public Player SourcePlayer { get; private set; }
        public Collider HitVolume => hitVolume;
        internal float DamageMultiplier { get; private set; } = 1f;
        internal IAttackReplay AreaReplay { private get; set; }
        internal Func<Vector3, IAttackReplay> CaptureProjectileReplay { private get; set; }
        internal IAttackReplay CaptureReplay(Vector3 contact) => AreaReplay ?? CaptureProjectileReplay?.Invoke(contact);
        public bool IsReady =>
            SourcePlayer != null && isActiveAndEnabled
            && (_areaActive || hitVolume != null && hitVolume.gameObject == gameObject && hitVolume.enabled);

        private void Awake()
        {
            if (hitVolume == null)
            {
                hitVolume = GetComponent<Collider>();
            }
        }

        public void Initialize(Player sourcePlayer)
        {
            Initialize(sourcePlayer, Physics.AllLayers);
        }

        public void Initialize(Player sourcePlayer, int collisionMask)
        {
            if (sourcePlayer == null)
            {
                throw new ArgumentNullException(nameof(sourcePlayer));
            }

            // Prevent reuse even after Unity destroys the source player.
            if (!ReferenceEquals(SourcePlayer, null))
            {
                throw new InvalidOperationException("A Resonating attack can only be initialized once.");
            }

            if (hitVolume == null)
            {
                hitVolume = GetComponent<Collider>();
            }

            if (hitVolume == null || hitVolume.gameObject != gameObject)
            {
                throw new InvalidOperationException("A Resonating attack needs a collider on the same GameObject.");
            }

            SourcePlayer = sourcePlayer;
            _collisionMask = collisionMask;
            AttachAccent();
        }

        internal bool CanHit(Collider other)
        {
            return other != null
                && (_collisionMask & (1 << other.gameObject.layer)) != 0
                && (_areaActive || hitVolume != null
                    && !Physics.GetIgnoreLayerCollision(hitVolume.gameObject.layer, other.gameObject.layer)
                    && !Physics.GetIgnoreCollision(hitVolume, other));
        }

        internal void BeginArea(Player sourcePlayer, int collisionMask)
        {
            SourcePlayer = sourcePlayer;
            _collisionMask = collisionMask;
            _areaActive = true;
            ResetDamageMultiplier();
            AttachAccent();
        }

        internal void EndArea()
        {
            _areaActive = false;
            AreaReplay = null;
            SourcePlayer = null;
        }

        internal void ApplyDamageMultiplier(float multiplier)
        {
            DamageMultiplier = Mathf.Max(DamageMultiplier, multiplier);
        }

        internal void ResetDamageMultiplier()
        {
            DamageMultiplier = 1f;
        }

        internal ResonanceVisualTuning PresentationTuning
        {
            get
            {
                foreach (var effect in compatibleEffects)
                    if (effect != null && effect.Visuals != null) return effect.Visuals;
                return null;
            }
        }

        private void AttachAccent()
        {
            foreach (var effect in compatibleEffects)
            {
                if (effect == null || effect.Visuals == null) continue;
                ResonanceAttackAccent.Attach(this, effect.Visuals);
                return;
            }
        }

        internal void ShowAreaAccent(Vector3[] points)
        {
            foreach (var effect in compatibleEffects)
            {
                if (effect == null || effect.Visuals == null) continue;
                ResonanceAttackAccent.PlayArea(this, effect.Visuals, points);
                return;
            }
        }

        internal bool Accepts(ReverberationEffect effect)
        {
            if (effect != null && acceptsAllStandardEffects)
                return effect.Glyph is ReverberationGlyph.Amp or ReverberationGlyph.Burst
                    or ReverberationGlyph.Encore or ReverberationGlyph.Reprise or ReverberationGlyph.Sustain;

            if (effect == null || compatibleEffects == null)
            {
                return false;
            }

            foreach (var compatibleEffect in compatibleEffects)
            {
                // runtime copies of an effect asset should still match by glyph
                if (compatibleEffect != null && compatibleEffect.Glyph == effect.Glyph)
                {
                    return true;
                }
            }

            return false;
        }

        internal void ActivateAlongSweep(Vector3 start, Vector3 end, float radius)
        {
            if (!IsReady || hitVolume is not SphereCollider sphere) return;
            var centerOffset = sphere.transform.TransformVector(sphere.center);
            ResonanceResolver.ActivateAlongSweep(this, start + centerOffset, end + centerOffset, radius);
        }
    }
}
