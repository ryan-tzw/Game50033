using System;
using UnityEngine;

namespace Game50033
{
    public class BossHealth : MonoBehaviour, IHittable
    {
        [SerializeField, Min(0.01f)] private float _bossHealthPoints = 20000f;
        [SerializeField, Min(-1f)]
        [Tooltip("Use -1 to start at full HP. Shows current HP during Play.")]
        private float _bossCurrentHealth = -1f;

        private bool _initialized;
        private bool _partyScaled;

        public float MaxHealth => _bossHealthPoints;
        public float CurrentHealth => _bossCurrentHealth;
        public bool IsDead { get; private set; }
        public float? FirstPhaseBreak => _phaseThreshold
            ?? (_bossTotalPhases > 1 ? (float?)(MaxHealth / _bossTotalPhases * _bossCurrentPhase) : null);

        // IHittable
        private MaterialPropertyBlock _hitProperties;
        private float _lastHitTime = float.NegativeInfinity;
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.15f;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        [SerializeField] private EnemyHitFeedbackTuning hitFeedback;
        [SerializeField] private Transform hitShakePivot;
        private SpriteRenderer _sr;
        private Vector3 _shakeRestPosition;
        private Vector3 _shakeDirection;
        private FinalStrikeTuning _fatalFeedback;
        internal HitInfo FinalHit { get; private set; }

        public event Action<float, float> HealthChanged;
        public event Action Dead;
        public event Action<int> ChangePhase;
        /// <summary>Every accepted hit, with HP lost after damage modifiers and the remaining HP cap.</summary>
        public event Action<HitInfo, float> Damaged;

        private int _bossNextPhase;
        private int _bossTotalPhases;
        private int _bossCurrentPhase;
        private float? _phaseThreshold;
        private BossDiscordance _discordance;

        internal void Initialize(int BossTotalPhases, float? maximumHealth = null, float? phaseThreshold = null)
        {
            if (_initialized) return;

            _bossHealthPoints = Mathf.Max(0.01f, maximumHealth ?? _bossHealthPoints);
            _phaseThreshold = phaseThreshold;
            _discordance = GetComponent<BossDiscordance>();
            _bossCurrentHealth = _bossCurrentHealth < 0f
                ? _bossHealthPoints
                : Mathf.Clamp(_bossCurrentHealth, 0f, _bossHealthPoints);

            _hitProperties = new MaterialPropertyBlock();
            _sr = GetComponentInChildren<SpriteRenderer>();
            if (hitShakePivot) _shakeRestPosition = hitShakePivot.localPosition;

            _bossTotalPhases = BossTotalPhases;
            _bossNextPhase = GetComponent<BaseBoss>().BossNextPhase;
            _bossCurrentPhase = GetComponent<BaseBoss>().Phase;
            _initialized = true;
        }

        internal void ScaleForParty(int playerCount)
        {
            if (_partyScaled || playerCount < 1) return;
            _partyScaled = true;

            var multiplier = Mathf.Min(playerCount, 4) / 4f;
            _bossHealthPoints *= multiplier;
            _bossCurrentHealth *= multiplier;
            _phaseThreshold *= multiplier;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        private void LateUpdate()
        {
            if (float.IsNegativeInfinity(_lastHitTime)) return;

            var elapsed = Time.time - _lastHitTime;
            var flashDuration = Mathf.Max(0.01f, _fatalFeedback ? _fatalFeedback.fatalFlashDuration
                : hitFeedback ? hitFeedback.flashDuration : hitFlashDuration);
            SetHitFlash(Mathf.Clamp01(1f - elapsed / flashDuration));

            var shakeDuration = _fatalFeedback ? _fatalFeedback.spriteShakeDuration : hitFeedback ? hitFeedback.shakeDuration : 0f;
            if (hitShakePivot && (_fatalFeedback || hitFeedback))
            {
                // the pivot moves the whole visual without overwriting the animator's jump height.
                var decay = shakeDuration > 0f ? Mathf.Clamp01(1f - elapsed / shakeDuration) : 0f;
                var shakeDistance = _fatalFeedback ? _fatalFeedback.spriteShakeDistance : hitFeedback.shakeDistance;
                var wobble = Mathf.Sin(elapsed * 60f) * decay * shakeDistance;
                hitShakePivot.localPosition = _shakeRestPosition + _shakeDirection * wobble;
            }
            else shakeDuration = 0f;

            if (elapsed >= Mathf.Max(flashDuration, shakeDuration))
                _lastHitTime = float.NegativeInfinity;
        }

        private void OnDisable()
        {
            _fatalFeedback = null;
            if (float.IsNegativeInfinity(_lastHitTime)) return;

            _lastHitTime = float.NegativeInfinity;
            SetHitFlash(0f);
            if (hitShakePivot) hitShakePivot.localPosition = _shakeRestPosition;
        }

        internal void BeginFatalFeedback(FinalStrikeTuning tuning, Vector3 direction)
        {
            _fatalFeedback = tuning;
            _lastHitTime = Time.time;
            if (hitShakePivot && hitShakePivot.parent)
                _shakeDirection = hitShakePivot.parent.InverseTransformDirection(direction);
            SetHitFlash(1f);
        }

        internal void EndFatalFeedback()
        {
            if (!_fatalFeedback) return;
            _fatalFeedback = null;
            _lastHitTime = float.NegativeInfinity;
            SetHitFlash(0f);
            if (hitShakePivot) hitShakePivot.localPosition = _shakeRestPosition;
        }

        /// <summary>
        /// False while the boss is dormant (not in the fight): player hits are ignored. Set by BaseBoss from its state;
        /// true by default so a health without a BaseBoss still takes hits.
        /// </summary>
        public bool AcceptsHits { get; internal set; } = true;

        public float TakeHit(in HitInfo hit) => AcceptsHits ? ApplyHit(hit, ignoreDiscordanceResistance: false) : 0f;

        internal void TakeDebugDamage()
        {
            var target = Mathf.Max(Mathf.Min(1f, MaxHealth), CurrentHealth * 0.5f);
            if (CurrentHealth > target)
                ApplyHit(new HitInfo(null, CurrentHealth - target, Vector3.zero), ignoreDiscordanceResistance: true);
        }

        internal void DebugKill() =>
            ApplyHit(new HitInfo(null, CurrentHealth, Vector3.zero), ignoreDiscordanceResistance: true);

        internal void DebugRestoreHealth()
        {
            if (!isActiveAndEnabled || IsDead) return;
            _bossCurrentHealth = MaxHealth;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        /// <summary>Returns the damage after resistance (what the hit dealt, not capped by the health left); 0 if ignored.</summary>
        private float ApplyHit(in HitInfo hit, bool ignoreDiscordanceResistance)
        {
            if (!isActiveAndEnabled || IsDead || hit.Damage <= 0f
                || float.IsNaN(hit.Damage) || float.IsInfinity(hit.Damage))
            {
                return 0f;
            }

            var damage = hit.Damage;
            var conventionalMultiplier = !ignoreDiscordanceResistance && _discordance != null
                ? _discordance.ConventionalDamageMultiplier
                : 1f;
            if (conventionalMultiplier != 1f)
            {
                var resonance = float.IsNaN(hit.ResonanceDamage) ? 0f : Mathf.Clamp(hit.ResonanceDamage, 0f, damage);
                damage = (damage - resonance) * conventionalMultiplier + resonance;
            }
            if (damage <= 0f) return 0f;

            var before = _bossCurrentHealth;
            _bossCurrentHealth = Mathf.Max(0f, _bossCurrentHealth - damage);
            DebugState.RecordPlayerDamage(gameObject.scene, hit, before - _bossCurrentHealth, damage);
            _lastHitTime = Time.time;
            if (hitShakePivot && hitShakePivot.parent)
                _shakeDirection = hitShakePivot.parent.InverseTransformDirection(hit.Direction);
            SetHitFlash(1f);

            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            Damaged?.Invoke(hit, before - _bossCurrentHealth);
            CheckPhaseThreshold();

            if (_bossCurrentHealth <= 0f)
            {
                FinalHit = hit;
                IsDead = true;
                Dead?.Invoke();
            }
            return damage;
        }

        internal void LowerToPhaseTwoForTesting()
        {
            if (!isActiveAndEnabled || IsDead || CurrentHealth <= 0f
                || FirstPhaseBreak is not float threshold || threshold <= 0f) return;

            var target = threshold - Mathf.Min(1f, threshold * 0.5f);
            if (CurrentHealth > target)
            {
                _bossCurrentHealth = target;
                HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            }
            CheckPhaseThreshold();
        }

        private void CheckPhaseThreshold()
        {
            var threshold = _phaseThreshold ?? MaxHealth / _bossTotalPhases * _bossCurrentPhase;
            if (CurrentHealth <= threshold && _bossNextPhase != _bossCurrentPhase)
                ChangePhase?.Invoke(_bossNextPhase);
        }

        private void SetHitFlash(float amount)
        {
            if (_sr == null)
            {
                return;
            }

            _sr.GetPropertyBlock(_hitProperties);
            _hitProperties.SetFloat(FlashAmountId, amount);
            _sr.SetPropertyBlock(_hitProperties);
        }
    }
}
