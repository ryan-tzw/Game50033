namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using System.Data.Common;
    using Unity.VisualScripting;
    using UnityEngine;
    using UnityEngine.AI;
    using UnityEngine.UIElements;
    using static Game50033.CymbalsTuning;

    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class BaseBossProjectile : MonoBehaviour, IParryable
    {
        protected TargetedBossAttack _targetedBossAttack;
        protected bool _initialized;

        protected Vector3 _start, _target, _targetDirection;
        protected float _windUpDuration, _activeDuration, _elapsed, _projectileSpeed, _windUpTimer, _projectileSpeedMultiplier;
        protected Player _targetedPlayer;
        protected BaseBoss _boss;
        protected bool _destroyOnArrival, _homing, _bouncy, _blockedByObstacles, _lingeringEffect, _piercing;
        protected GameObject _lingeringObject;

        protected Vector3 _lockedPosition;
        protected bool _lockPosition;

        // If the projectile uses animator for animations
        protected Animator _animator;
        protected TrailRenderer _trail;
        protected bool _destroying;
        private HashSet<Player> _parriedBy;
        private Collider _parryVolume;

        // a parry shield ends the projectile where it was met, as a wall would. Attacks that must carry on
        // (EndsWhenParried false) pass through instead and never damage that player afterwards.
        protected virtual bool EndsWhenParried => true;
        public virtual bool CanBeParried => _initialized && !_destroying && _elapsed >= _windUpDuration;
        public Vector3 ParryPosition => transform.position;
        public float ParryRadius
        {
            get
            {
                if (!_parryVolume) _parryVolume = GetComponent<Collider>();
                if (!_parryVolume) return 0f;
                var extents = _parryVolume.bounds.extents;
                return Mathf.Max(extents.x, extents.z);
            }
        }

        public void OnParried(Player parrier, Vector3 point)
        {
            if (!EndsWhenParried)
            {
                (_parriedBy ??= new HashSet<Player>()).Add(parrier);
                return;
            }
            transform.position = point;
            DestroyProjectile();
        }

        public virtual bool ControlsBoss => false;
        public virtual void InterruptBossControl() { }
        public virtual bool CanLaunch(Vector3 position, Vector3 direction) => true;

        protected static Vector3 GetLaunchPosition(Vector3 origin) => origin + Vector3.up * 0.15f;

        protected static readonly int HitStateId = Animator.StringToHash("Hit");

        protected void Start()
        {
            var session = _targetedPlayer != null ? _targetedPlayer.Session : null;
            if (session == null) session = FindAnyObjectByType<GameSession>();
            if (session == null) return;

            // lingering effects and projectile variants use their authored collider on this object.
            foreach (var volume in GetComponents<Collider>())
                session.Debug.RegisterBossCollider(this, volume);
        }

        public void InitializeProjectile(Player player, BaseBoss boss, Vector3 target, TargetedBossAttack targetedBossAttack)
        {
            _targetedPlayer = player;
            _targetedBossAttack = targetedBossAttack;
            _destroyOnArrival = targetedBossAttack.destroyOnArrival;
            _homing = targetedBossAttack.homing;
            _projectileSpeed = targetedBossAttack.projectileSpeed * targetedBossAttack.projectileSpeedMultiplier;
            _bouncy = targetedBossAttack.bouncy;
            _blockedByObstacles = targetedBossAttack.blockedByObstacles;
            _lingeringEffect = targetedBossAttack.lingeringEffect;
            _lingeringObject = targetedBossAttack.lingeringObject;
            _piercing = targetedBossAttack.piercing;
            _boss = boss;
            SetSpriteDirection();

            try { _animator = GetComponentInChildren<Animator>(); }
            catch { }
            try { _trail = GetComponentInChildren<TrailRenderer>(); }
            catch { }

            Initialize(target);
        }

        protected virtual void Initialize(Vector3 target)
        {

            _target = GetLaunchPosition(target);

            float dropHeight = _targetedBossAttack.projectileHomingHeight;
            if (dropHeight > 0f)
            {
                _start = _target + Vector3.up * dropHeight;
            }
            else
            {
                _start = GetLaunchPosition(transform.position);
            }

            transform.position = _start;


            float _distanceToTarget = Vector3.Distance(_start, _target);
            _targetDirection = (_target - _start).normalized;

            //_windUpDuration = _homing ? _targetedBossAttack.windUpTime : 0f;
            //_windUpDuration = _targetedBossAttack.windUpTime;
            _windUpDuration = 0f;
            _windUpTimer = 0f;
            _activeDuration = _destroyOnArrival ? Mathf.Max(_distanceToTarget / _projectileSpeed, 0.01f) : _targetedBossAttack.activeTime;
            _elapsed = 0f;
            _initialized = true;
        }

        protected void Update()
        {
            if (_initialized)
            {
                if (!_initialized || _destroying) return;
                _elapsed += Time.deltaTime;
                WindUpAttack();
            }
        }

        protected virtual void LateUpdate()
        {
            if (_lockPosition) transform.position = _lockedPosition;
        }

        public virtual void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || _destroying) return;
            if (other.TryGetComponent(out Player player))
            {
                if (TryDamagePlayer(player) && !_piercing) DestroyProjectile();
                return;
            }

            bool isWall = other.CompareTag("Wall") || (other.transform.parent != null && other.transform.parent.CompareTag("Wall"));
            if (isWall)
            {
                Vector3 contactPoint = transform.position;
                Vector3 otherContactPoint = other.ClosestPoint(contactPoint);

                if (_bouncy)
                {
                    if ((_targetDirection.x * _targetDirection.z) > 0)
                    {
                        if (Mathf.Abs(contactPoint.x - otherContactPoint.x) < 0.001) _targetDirection = new Vector3(_targetDirection.x, _targetDirection.y, -_targetDirection.z);
                        else _targetDirection = new Vector3(-_targetDirection.x, _targetDirection.y, _targetDirection.z);
                    }
                    else if ((_targetDirection.x * _targetDirection.z) < 0)
                    {
                        if (Mathf.Abs(contactPoint.z - otherContactPoint.z) < 0.001) _targetDirection = new Vector3(-_targetDirection.x, _targetDirection.y, _targetDirection.z);
                        else _targetDirection = new Vector3(_targetDirection.x, _targetDirection.y, -_targetDirection.z);
                    }
                    else { _targetDirection = -_targetDirection; }
                }
                else if (_blockedByObstacles) DestroyProjectile();

            }


        }

        protected bool TryDamagePlayer(Player player)
        {
            if (_parriedBy != null && _parriedBy.Contains(player)) return false;
            var incomingFrom = -_targetDirection;
            if (incomingFrom == Vector3.zero) incomingFrom = transform.position - player.transform.position;
            if (!player.Health.TryTakeDamage(1, incomingFrom)) return false;

            Debug.Log("Player damaged");
            if (_targetedBossAttack != null) _targetedBossAttack.PlayImpactSound();
            return true;
        }

        protected virtual void WindUpAttack()
        {
            if (_elapsed >= _windUpDuration) { StrikePosition(); }
            else
            {
                _target = _targetedBossAttack.RetrievePlayerPosition(_targetedPlayer) + new Vector3(0f, _targetedBossAttack.projectileHomingHeight, 0f);
                MoveTowards(_target);
            }
        }


        protected virtual void MoveTowards(Vector3 position)
        {
            transform.position = position;
        }

        protected virtual void StrikePosition()
        {
            float t = Mathf.Clamp01((_elapsed - _windUpDuration) / _activeDuration);

            Vector3 position;

            if (_targetedBossAttack.projectileHomingHeight > 0f)
            {
                position = Vector3.Lerp(_start, _target, t * t);
            }
            else
            {
                position = transform.position + (_targetDirection * _projectileSpeed * Time.deltaTime);
            }
            HideBoss();
            MoveTowards(position);
            // Debug.Log($"Projectile: {_target} to {_newTarget}, moving towards {position}");

            if (t >= 1f && _destroyOnArrival) OnArrival();
            else if (_elapsed >= _windUpDuration + _activeDuration + 0.1f) DestroyProjectile();
        }

        protected virtual void OnArrival() => DestroyProjectile();

        protected virtual void HideBoss() { } //Mainly for Charge

        public virtual void DestroyProjectile()
        {
            if (_destroying) return;
            _destroying = true;

            _lockedPosition = transform.position;
            _lockPosition = true;

            if (_trail) _trail.enabled = false;

            if (_animator != null && _animator.HasState(0, HitStateId))
            {
                StartCoroutine(PlayHitThenDestroy());
            }
            else
            {
                CheckLingeringEffect();
                Destroy(gameObject);
            }

            _windUpTimer = _windUpDuration;
        }
        protected IEnumerator PlayHitThenDestroy()
        {
            _animator.Play(HitStateId);
            yield return null;
            if (_animator)
                try { yield return new WaitUntil(() => _animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f); }
                finally { }
            CheckLingeringEffect();
            Destroy(gameObject);
        }

        protected void CheckLingeringEffect()
        {
            if (_lingeringEffect && _lingeringObject != null)
                Instantiate(_lingeringObject, transform.position, Quaternion.identity);
        }
        protected virtual void SetSpriteDirection() { }
    }
}
