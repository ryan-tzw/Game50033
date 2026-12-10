
namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UI;
    using System.Collections.Generic;
    using System.Collections;

    public enum BossState
    {
        Inactive,
        Positioning,
        Waiting,
        Attacking,
        Recovering,
        PhaseTransition,
        Dead,
        Dying
    }

    /// <summary>Coordinates the encounter lifecycle and selects when to position and cast.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossHealth), typeof(BossMovement), typeof(BossAttacks))]
    public class BaseBoss : MonoBehaviour, IEncounterBoss
    {
        // IEncounterBoss: what the encounter may know about this boss (victory, fight stats, Discordance fill rate).
        public bool IsDefeated => Health != null && Health.IsDead;
        public bool DeathPresentationComplete => State == BossState.Dead;
        public int Phase => Attacks != null ? Attacks.CurrentPhase : 1;
        public event System.Action<IEncounterBoss> Defeated;
        public event System.Action<HitInfo, float> Damaged;
        public event System.Action<int> PhaseChanged;

        public BossMovement Movement { get; private set; }
        public BossHealth Health { get; private set; }
        public BossAttacks Attacks { get; private set; }
        private bool _initialized;

        protected GameSession _session;
        private IReadOnlyList<Player> _suppliedTargets;
        public IReadOnlyList<Player> Targets => _suppliedTargets
            ?? (_session != null ? _session.LivingPlayers : System.Array.Empty<Player>());

        public int BossTotalPhases;
        public int BossNextPhase = 2;

        protected SpriteRenderer _sr;
        protected Rigidbody _rb;

        [SerializeField] private string _bossName;
        [SerializeField] private Slider _healthBar;
        [SerializeField] private Text _bossText;

        public string DisplayName => string.IsNullOrWhiteSpace(_bossName) ? name : _bossName;

        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int IsWalkingId = Animator.StringToHash("IsWalking");
        private readonly int IntroId = Animator.StringToHash("Encounter");
        protected static readonly int PhaseChangeId = Animator.StringToHash("ChangingPhase");

        protected Animator _attackAnimator;
        protected virtual bool PlayAttackAnimationOnStart => true;

        private BossState _state;

        /// <summary>
        /// Inactive means not in the fight (before the encounter starts it, or after it ends): the boss neither
        /// acts nor takes hits, and is not a target.
        /// </summary>
        public BossState State
        {
            get => _state;
            private set
            {
                _state = value;
                if (Health) Health.AcceptsHits = value != BossState.Inactive;
            }
        }

        /// <summary>Whether player aiming may pick this boss: it is in the fight and alive.</summary>
        public bool CanBeTargeted => isActiveAndEnabled && State != BossState.Inactive && !IsDefeated
            && Health && !Health.IsDead;

        private bool _startRequested;
        private bool _cancelRequested;
        private int _pendingPhase;
        private Coroutine _phaseRoutine;
        private Coroutine _deathRoutine;
        private Player _positioningTarget;
        private BaseBossAttack _plannedAttack;
        private float _positioningDeadline;
        private Vector3 _positioningDestination;
        private bool _holdingPosition;
        private bool _repositionedForCast;

        protected BaseBossAttack PlannedAttack => _plannedAttack;
        protected Player PositioningTarget => _positioningTarget;

        protected void Awake()
        {
            _sr = GetComponentInChildren<SpriteRenderer>();
            Initialize();
            _rb = GetComponent<Rigidbody>();
            _rb.constraints |= RigidbodyConstraints.FreezePositionY;

            if (_sr != null)
            {
                _attackAnimator = _sr.GetComponent<Animator>();
            }

            if (!_bossText) _bossText = GameObject.Find("BossText")?.GetComponent<Text>();
            if (!_healthBar) _healthBar = GameObject.Find("BossHealthBar")?.GetComponent<Slider>();
            HandleHealthChange(Health.CurrentHealth, Health.MaxHealth);

            if (BossNextPhase != 2) BossNextPhase = 2;
        }

        private void Start()
        {
            // development scenes without an encounter controller begin when the scene is ready.
            var encounter = FindFirstObjectByType<EncounterManager>();
            if (!encounter || !encounter.ManagesBoss(this)) StartEncounter(_session ? _session.Players.Count : 0);
        }

        /// <summary>Joins the fight. The EncounterManager calls this when it starts the fight (after any intro).</summary>
        public void StartEncounter(int playerCount)
        {
            if (State != BossState.Inactive || IsDefeated) return;
            Health.ScaleForParty(playerCount);
            _startRequested = true;
            SetState(BossState.Waiting);
        }

        public void RequestEncounterCancellation() => _cancelRequested = true;

        internal bool CanDebugEnterPhaseTwo => isActiveAndEnabled && !IsDefeated && !_cancelRequested
            && Phase == 1 && BossTotalPhases > 1 && _pendingPhase == 0
            && State is not (BossState.Inactive or BossState.PhaseTransition) && Health && Health.FirstPhaseBreak is > 0f;

        internal void DebugEnterPhaseTwo()
        {
            if (CanDebugEnterPhaseTwo) Health.LowerToPhaseTwoForTesting();
        }

        public void PlayAnimationTrigger(int triggerId)
        {
            if (_attackAnimator != null) _attackAnimator.SetTrigger(triggerId);
        }

        internal void Initialize()
        {
            if (_initialized) return;

            _session = FindFirstObjectByType<GameSession>();

            Movement = GetComponent<BossMovement>();
            Health = GetComponent<BossHealth>();
            Health.AcceptsHits = State != BossState.Inactive;
            Attacks = GetComponent<BossAttacks>();
            Movement.Initialize(_sr);
            Attacks.Initialize();
            // If no phase count was set, use the phases assigned to BossAttacks.
            if (BossTotalPhases <= 0) BossTotalPhases = Attacks.ConfiguredPhaseCount;
            if (BossTotalPhases <= 0) Debug.LogError("Boss has no configured attack phases.", this);
            InitializeHealth();
            Health.HealthChanged += HandleHealthChange;
            Health.Dead += Die;
            Health.ChangePhase += HandleHealthPhase;
            Health.Damaged += (hit, applied) => Damaged?.Invoke(hit, applied);

            _initialized = true;
        }

        protected virtual void InitializeHealth() => Health.Initialize(BossTotalPhases);

        private void OnEnable()
        {
            // disabling the boss (e.g. the encounter freezing it after the fight) pauses its parts with it.
            if (Movement) Movement.enabled = true;
            if (Attacks) Attacks.enabled = true;
            if (Attacks) Attacks.StartedAttack += HandleAttackStarted;
        }

        private void HandleAttackStarted()
        {
            if (_attackAnimator != null && PlayAttackAnimationOnStart) _attackAnimator.SetTrigger(AttackId);
        }

        protected virtual void OnDisable()
        {
            if (_phaseRoutine != null) StopCoroutine(_phaseRoutine);
            _phaseRoutine = null;
            if (_deathRoutine != null) StopCoroutine(_deathRoutine);
            _deathRoutine = null;
            _pendingPhase = 0;
            _startRequested = false;
            _cancelRequested = false;
            _plannedAttack = null;
            _positioningTarget = null;
            if (State is not (BossState.Dead or BossState.Dying)) State = BossState.Inactive;
            if (Movement) Movement.enabled = false;
            if (Attacks)
            {
                Attacks.StartedAttack -= HandleAttackStarted;
                Attacks.enabled = false;
            }
        }

        public void SetTargets(IReadOnlyList<Player> livingPlayers) => _suppliedTargets = livingPlayers;

        protected virtual void Update()
        {
            if (State is BossState.Dead or BossState.Dying) return;
            if (_attackAnimator) _attackAnimator.SetBool(IsWalkingId, Movement.IsMoving);

            switch (State)
            {
                case BossState.Inactive:
                    // a defeat during an intro must also cancel the deferred start.
                    if (_cancelRequested) _startRequested = false;
                    _cancelRequested = false;
                    return;
                case BossState.Attacking:
                case BossState.Recovering:
                    Attacks.Tick();
                    if (Attacks.IsAttacking)
                    {
                        if (Attacks.IsRecovering) SetState(BossState.Recovering);
                        return;
                    }
                    SetState(BossState.Waiting);
                    if (Attacks.IsPostAttackIdle) Movement.StopMovement();
                    break;
                case BossState.PhaseTransition:
                    Attacks.Tick();
                    if (!_cancelRequested) return;
                    if (_phaseRoutine != null) StopCoroutine(_phaseRoutine);
                    _phaseRoutine = null;
                    Movement.StopMovement();
                    break;
                default:
                    Attacks.Tick();
                    break;
            }

            if (_cancelRequested)
            {
                _cancelRequested = false;
                _startRequested = false;
                _pendingPhase = 0;
                _plannedAttack = null;
                _positioningTarget = null;
                Attacks.ClearReservation();
                Attacks.ClearPostAttackIdle();
                SetState(BossState.Inactive);
                return;
            }

            if (_pendingPhase > Phase)
            {
                SetState(BossState.PhaseTransition);
                Attacks.ClearReservation();
                _plannedAttack = null;
                var phase = _pendingPhase;
                _pendingPhase = 0;
                _phaseRoutine = StartCoroutine(RunPhaseTransition(phase));
                return;
            }

            if (Attacks.IsPostAttackIdle) return;

            if (TryCastPriorityAttack())
            {
                SetState(BossState.Attacking);
                return;
            }

            var targets = Targets;
            if (targets.Count == 0)
            {
                _plannedAttack = null;
                _positioningTarget = null;
                Attacks.ClearReservation();
                SetState(BossState.Waiting);
                return;
            }

            // hold the target while it remains eligible, including across attack reservations.
            var targetValid = false;
            for (var i = 0; i < targets.Count; i++)
                if (targets[i] == _positioningTarget && _positioningTarget) { targetValid = true; break; }
            if (!targetValid)
            {
                _positioningTarget = targets[Random.Range(0, targets.Count)];
                _holdingPosition = false;
            }
            if (!_positioningTarget || !Attacks.isActiveAndEnabled)
            {
                SetState(BossState.Waiting);
                return;
            }

            FacePositioningTarget(_positioningTarget);
            var hadReservation = Attacks.ReservedAttack.attack;
            if (!Attacks.TryReserve())
            {
                SetState(BossState.Waiting);
                return;
            }

            var entry = Attacks.ReservedAttack;
            if (!hadReservation || !_plannedAttack)
            {
                _plannedAttack = entry.attack.GetComponent<BaseBossAttack>();
                if (!_plannedAttack)
                {
                    Attacks.RejectReservation();
                    SetState(BossState.Waiting);
                    return;
                }
                SetState(BossState.Waiting);
                _positioningDeadline = Time.time + (entry.positioning.timeout > 0f ? entry.positioning.timeout : 4f);
                _positioningDestination = _plannedAttack.GetPositioningDestination(this, entry.positioning);
                _holdingPosition = false;
                _repositionedForCast = false;
            }

            // once the pre-cast move starts, commit to its landing instead of chasing a moving target again.
            var position = _repositionedForCast
                ? new BossPositioning(Movement.Position, canCast: true, arrived: true)
                : _plannedAttack.EvaluatePositioning(this, _positioningTarget,
                    entry.positioning, _positioningDestination, _holdingPosition);
            if (!position.CanCast && State == BossState.Waiting && Attacks.CanCast
                && TryRepositionBeforeCast(_plannedAttack, _positioningTarget))
            {
                _repositionedForCast = true;
                return;
            }

            _holdingPosition = position.Arrived && position.CanCast;
            var timedOut = Time.time >= _positioningDeadline;
            if (timedOut && !position.CanCast)
            {
                Attacks.RejectReservation();
                SetState(BossState.Waiting);
                return;
            }
            if (Attacks.CanCast && position.CanCast &&
                (_holdingPosition || timedOut || entry.positioning.castBeforeArrival))
            {
                SetState(BossState.Waiting);
                if (Attacks.TryCast()) SetState(BossState.Attacking);
                return;
            }

            // stop on arrival, or on timeout if only a preference is unsatisfied.
            if (_holdingPosition || timedOut)
            {
                SetState(BossState.Waiting);
                return;
            }
            SetState(BossState.Positioning);
            Movement.MoveTowards(position.Destination);
        }

        protected virtual void FacePositioningTarget(Player player) => Movement.FaceTowards(player.transform.position);

        protected virtual bool TryRepositionBeforeCast(BaseBossAttack attack, Player target) => false;

        protected virtual bool TryCastPriorityAttack() => false;

        internal virtual float GetPostAttackIdleDuration(BaseBossAttack attack) => 0f;

        protected bool IsPositioningInterrupted => _cancelRequested || _pendingPhase > Phase;

        protected void ClearPreCastReposition() => _repositionedForCast = false;

        public void PlayIntro()
        {
            if (_attackAnimator && System.Array.Exists(_attackAnimator.parameters,
                parameter => parameter.nameHash == IntroId && parameter.type == AnimatorControllerParameterType.Trigger))
                _attackAnimator.SetTrigger(IntroId);
        }

        private void SetState(BossState state)
        {
            if (State == state) return;
            if (State == BossState.Positioning) Movement.StopMovement();
            State = state;
        }

        private void HandleHealthChange(float currentHealth, float maxHealth)
        {
            if (_healthBar) { _healthBar.value = currentHealth / maxHealth; }
            if (_bossText) { _bossText.text = $"{_bossName}: {currentHealth}/{maxHealth}"; }
        }

        protected virtual void Die()
        {
            var presentation = CreateDeathPresentation();
            SetState(presentation == null ? BossState.Dead : BossState.Dying);
            if (_phaseRoutine != null) StopCoroutine(_phaseRoutine);
            _phaseRoutine = null;
            _pendingPhase = 0;
            Attacks.ClearReservation();
            Attacks.EndCast();
            Movement.StopMovement();

            OnDeathStarted();
            if (presentation != null) _deathRoutine = StartCoroutine(FinishDeathPresentation(presentation));
            else CompleteDeath();
        }

        protected virtual IEnumerator CreateDeathPresentation() => null;
        protected virtual void OnDeathStarted() { }

        private IEnumerator FinishDeathPresentation(IEnumerator presentation)
        {
            yield return presentation;
            _deathRoutine = null;
            SetState(BossState.Dead);
            CompleteDeath();
        }

        private void CompleteDeath()
        {
            Defeated?.Invoke(this);
            gameObject.SetActive(false);
        }

        private void HandleHealthPhase(int phaseNumber)
        {
            if (phaseNumber > Phase && phaseNumber <= BossTotalPhases)
                _pendingPhase = Mathf.Max(_pendingPhase, phaseNumber);
        }

        private IEnumerator RunPhaseTransition(int phaseNumber)
        {
            yield return PreparePhaseTransition();
            HandlePhaseChange(phaseNumber);
            BossNextPhase = Mathf.Min(Phase + 1, BossTotalPhases);
            PhaseChanged?.Invoke(Phase);
            yield return PlayAnimationInPlace(PhaseChangeId);
            _phaseRoutine = null;
            SetState(BossState.Waiting);
        }

        protected virtual IEnumerator PreparePhaseTransition()
        {
            yield break;
        }

        protected virtual void HandlePhaseChange(int phaseNumber)
        {
            Attacks.SetPhase(phaseNumber);
            Attacks.SetAttackIntervalTime(2);
            Attacks.SetProjectileSpeed(1.5f);
        }

        public void SetVisibility(bool visibility)
        {
            _sr.gameObject.SetActive(visibility);
        }

        public void SetPosition(Vector3 position)
        {
            if (_rb != null) _rb.position = position;
            transform.position = position;
        }

        private IEnumerator PlayAnimationInPlace(int animationId)
        {
            if (!_attackAnimator || !System.Array.Exists(_attackAnimator.parameters,
                parameter => parameter.nameHash == animationId && parameter.type == AnimatorControllerParameterType.Trigger))
                yield break;

            var initialState = _attackAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            _attackAnimator.SetTrigger(animationId);

            // the animation may be missing or interrupted. never stall the encounter on its trigger.
            var deadline = Time.time + 5f;
            var entered = false;
            while (Time.time < deadline && _attackAnimator.isActiveAndEnabled)
            {
                yield return null;
                var state = _attackAnimator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != initialState) entered = true;
                if (entered && (state.fullPathHash == initialState || state.normalizedTime >= 1f))
                    yield break;
            }
        }

    }
}
