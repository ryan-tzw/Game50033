namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    public class BossAttacks : MonoBehaviour
    {
        [SerializeField] private AttackSet phase1;
        [SerializeField] private AttackSet phase2;
        [SerializeField] private AttackSet phase3;
        [SerializeField] private float BossAttackInterval = 3f;

        private static readonly List<AttackEntry> EmptyDeck = new();
        private readonly HashSet<GameObject> _failedReservations = new();
        private BaseBoss _boss;
        private BossAttackStack _stack;
        private BossDiscordance _discordance;
        private BaseBossAttack _activeAttack;
        private float _attackEndsAt;
        private float _recoveryDuration, _recoveryRemaining, _recoveryTickAt;
        private float _postAttackIdleRemaining, _postAttackIdleTickAt;
        private float _phaseIdleUntil;
        private float _retryAt;
        private bool _hasActiveAttack;
        private bool _recovering;
        private bool _reservedFromDeck;
        private float bossAttackIntervalTimer;
        private float _projectileSpeedMultiplier = 1f;

        public int CurrentPhase = 1;
        public bool IsAttacking => _hasActiveAttack;
        internal bool IsRecovering => _recovering;
        internal bool IsPostAttackIdle => Time.time < _phaseIdleUntil || _postAttackIdleRemaining > 0f;
        internal float RecoveryMultiplier => _discordance ? Mathf.Max(0.05f, _discordance.RecoveryMultiplier) : 1f;
        internal float RecoveryProgress => _recoveryDuration > 0f
            ? 1f - Mathf.Clamp01(_recoveryRemaining / _recoveryDuration) : 1f;
        internal bool CanCast => isActiveAndEnabled && !_hasActiveAttack && !IsPostAttackIdle && bossAttackIntervalTimer <= 0f;
        internal AttackEntry ReservedAttack { get; private set; }
        public event Action StartedAttack;

        public int ConfiguredPhaseCount => phase3 != null ? 3 : phase2 != null ? 2 : phase1 != null ? 1 : 0;
        internal IReadOnlyList<AttackEntry> DebugAttackOptions => GetPhaseAttacks();
        internal GameObject DebugQueuedAttack { get; private set; }
        internal GameObject DebugRepeatedAttack { get; private set; }

        internal void Initialize()
        {
            _boss = GetComponent<BaseBoss>();
            _stack = GetComponent<BossAttackStack>();
            _discordance = GetComponent<BossDiscordance>();
            _stack.RegisterAttacks(GetPhaseAttacks());
        }

        internal void Tick()
        {
            if (bossAttackIntervalTimer > 0f)
            {
                var scale = !_hasActiveAttack && _discordance ? _discordance.AttackDelayMultiplier : 1f;
                bossAttackIntervalTimer -= Time.deltaTime / Mathf.Max(0.05f, scale);
            }

            if (_postAttackIdleRemaining > 0f)
            {
                var idleMultiplier = _discordance ? _discordance.IdleMultiplier : 1f;
                _postAttackIdleRemaining = idleMultiplier > 0f
                    ? Mathf.Max(0f, _postAttackIdleRemaining - (Time.time - _postAttackIdleTickAt) / idleMultiplier)
                    : 0f;
                _postAttackIdleTickAt = Time.time;
            }

            if (!_hasActiveAttack) return;
            if (!_recovering && (!_activeAttack || Time.time >= _attackEndsAt))
            {
                var controlled = _activeAttack && _activeAttack.ControlsBoss;
                BeginRecovery(_activeAttack);
                if (controlled) _activeAttack.Cancel();
            }

            if (!_recovering) return;

            // spend authored recovery time at the current rate, preserving progress across threshold changes.
            _recoveryRemaining -= (Time.time - _recoveryTickAt) / RecoveryMultiplier;
            _recoveryTickAt = Time.time;
            if (_recoveryRemaining > 0f) return;

            var idleDuration = _activeAttack ? _boss.GetPostAttackIdleDuration(_activeAttack) : 0f;
            EndCast();
            if (!_discordance || _discordance.IdleMultiplier > 0f)
            {
                _postAttackIdleRemaining = Mathf.Max(0f, idleDuration);
                _postAttackIdleTickAt = Time.time;
            }
        }

        private void OnDisable()
        {
            DebugQueuedAttack = null;
            DebugRepeatedAttack = null;
            ClearReservation();
            EndCast();
        }

        internal void ClearDebugOverrides()
        {
            DebugQueuedAttack = null;
            DebugRepeatedAttack = null;
            ClearReservation(restoreDeckCard: true);
        }

        internal void QueueDebugAttack(GameObject prefab)
        {
            if (!FindEntry(prefab).attack) return;
            ClearReservation(restoreDeckCard: true);
            DebugQueuedAttack = prefab;
        }

        internal void SetDebugRepeat(GameObject prefab)
        {
            var repeat = FindEntry(prefab).attack;
            if (repeat == DebugRepeatedAttack) return;
            ClearReservation(restoreDeckCard: true);
            DebugRepeatedAttack = repeat;
        }

        private AttackEntry FindEntry(GameObject prefab)
        {
            if (prefab)
                foreach (var entry in GetPhaseAttacks())
                    if (entry.attack == prefab && entry.count > 0) return entry;
            return default;
        }

        internal bool TryReserve()
        {
            if (IsPostAttackIdle) return false;
            if (ReservedAttack.attack) return true;
            if (!isActiveAndEnabled || Time.time < _retryAt) return false;

            var debug = DebugQueuedAttack ? DebugQueuedAttack : DebugRepeatedAttack;
            DebugQueuedAttack = null;
            if (debug)
            {
                var entry = FindEntry(debug);
                if (CanReserve(entry))
                {
                    ReservedAttack = entry;
                    return true;
                }
            }

            var attempts = _stack.SelectionAttemptLimit;
            while (attempts-- > 0)
            {
                var candidate = _stack.GetNext();
                if (!candidate.attack) break;
                if (_failedReservations.Contains(candidate.attack) || !CanReserve(candidate)) continue;
                ReservedAttack = candidate;
                _reservedFromDeck = true;
                return true;
            }

            _failedReservations.Clear();
            _retryAt = Time.time + 0.25f;
            return false;
        }

        private bool CanReserve(AttackEntry entry) => entry.attack
            && entry.attack.TryGetComponent<BaseBossAttack>(out var attack) && attack.CanReserve(_boss);

        internal void RejectReservation()
        {
            var prefab = ReservedAttack.attack;
            if (prefab == DebugRepeatedAttack) _retryAt = Time.time + 0.25f;
            else if (prefab) _failedReservations.Add(prefab);
            ReservedAttack = default;
            _reservedFromDeck = false;
        }

        internal void ClearReservation(bool restoreDeckCard = false)
        {
            if (restoreDeckCard && _reservedFromDeck && ReservedAttack.attack)
                _stack.ReturnCard(ReservedAttack);
            ReservedAttack = default;
            _reservedFromDeck = false;
            _failedReservations.Clear();
            _retryAt = 0f;
        }

        internal bool TryCast() => CanCast && TryCast(ReservedAttack, priority: false);

        internal bool TryCastPriority(GameObject prefab) =>
            isActiveAndEnabled && !_hasActiveAttack && !IsPostAttackIdle && TryCast(FindEntry(prefab), priority: true);

        private bool TryCast(AttackEntry entry, bool priority)
        {
            var prefab = entry.attack;
            if (!prefab || _boss.Targets.Count == 0) return false;

            var instance = Instantiate(prefab, _boss.transform.position, Quaternion.identity);
            var attack = instance.GetComponent<BaseBossAttack>();
            if (attack is TargetedBossAttack targeted)
                targeted.SetProjectileSpeedMultiplier(_projectileSpeedMultiplier);
            if (attack)
            {
                attack.PositioningSettings = entry.positioning;
                attack.Setup(_boss);
            }
            if (!attack || !attack.CanStart)
            {
                Destroy(instance);
                if (!priority) RejectReservation();
                return false;
            }

            ClearReservation(restoreDeckCard: priority);
            _activeAttack = attack;
            _hasActiveAttack = true;
            _attackEndsAt = Time.time + Mathf.Max(0f, attack.ControlsBoss ? attack.BossControlTimeout : attack.CastDuration);
            _recoveryDuration = _recoveryRemaining = Mathf.Max(0f, attack.MandatoryRecovery);
            attack.BossControlReleased += BeginRecovery;
            if (!priority) bossAttackIntervalTimer = BossAttackInterval;
            StartedAttack?.Invoke();
            attack.Attack();
            return true;
        }

        internal void BeginRecovery(BaseBossAttack attack)
        {
            if (attack != _activeAttack || _recovering) return;
            _recovering = true;
            _recoveryTickAt = Time.time;
        }

        internal void EndCast()
        {
            ClearPostAttackIdle();
            var attack = _activeAttack;
            _activeAttack = null;
            _hasActiveAttack = false;
            _recovering = false;
            if (!attack) return;

            attack.BossControlReleased -= BeginRecovery;
            attack.Cancel();
            Destroy(attack.gameObject);
        }

        public void SetPhase(int phase)
        {
            ClearReservation();
            if (CurrentPhase == phase) return;
            ClearPostAttackIdle();
            CurrentPhase = phase;
            _stack.RegisterAttacks(GetPhaseAttacks());
            if (!FindEntry(DebugQueuedAttack).attack) DebugQueuedAttack = null;
            if (!FindEntry(DebugRepeatedAttack).attack) DebugRepeatedAttack = null;
        }

        internal void StartPhaseTransitionIdle(float duration) => _phaseIdleUntil = Time.time + Mathf.Max(0f, duration);

        internal void ClearPostAttackIdle()
        {
            _phaseIdleUntil = 0f;
            _postAttackIdleRemaining = 0f;
        }

        public void SetAttackIntervalTime(float intervalTime) => BossAttackInterval = intervalTime;

        public void SetProjectileSpeed(float value) => _projectileSpeedMultiplier = value;

        private List<AttackEntry> GetPhaseAttacks()
        {
            var set = CurrentPhase switch { 2 => phase2, 3 => phase3, _ => phase1 };
            return set ? set.attacks : EmptyDeck;
        }
    }
}
