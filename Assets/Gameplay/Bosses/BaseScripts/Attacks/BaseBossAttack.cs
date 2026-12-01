namespace Game50033
{
    using UnityEngine;
    public abstract class BaseBossAttack : MonoBehaviour
    {
        protected int _attackDamage = 1;
        protected float startTime;
        public float windUpTime;
        public float activeTime;
        public float recoveryTime;
        public virtual float ExtraDuration => 0f;
        protected BaseBoss boss;

        public bool IsChanneling { get; protected set; }
        public virtual bool CanStart => true;
        internal virtual bool CanReserve(BaseBoss owner) => true;
        internal BossAttackPositioning PositioningSettings { get; set; }

        // ordinary projectile casts finish their windup before the boss starts recovery.
        internal virtual float CastDuration => windUpTime;
        internal virtual float MandatoryRecovery => recoveryTime;

        public virtual BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding) =>
            settings.Evaluate(owner.Movement.Position, target, destination, holding);

        public virtual Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings) => Vector3.zero;

        // an attack can retain control until it signals that the boss is free.

        public virtual bool ControlsBoss => false;
        public virtual float BossControlTimeout => 0f;
        public event System.Action<BaseBossAttack> BossControlReleased;

        protected void NotifyBossControlReleased() => BossControlReleased?.Invoke(this);

        protected virtual void Awake() { startTime = Time.time; }

        protected virtual void OnDisable() { Cancel(); }

        protected virtual void ChannelAttack() { IsChanneling = true; }
        public virtual void Attack() { IsChanneling = false; }
        public abstract void Cancel();

        public virtual void Setup(BaseBoss owner)
        {
            boss = owner;
        }
    }
}
