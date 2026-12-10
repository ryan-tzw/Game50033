namespace Game50033
{
    using UnityEngine;

    public enum PlayerAttackPhase
    {
        None,
        Windup,
        Active,
        Recovery,
    }

    [System.Flags]
    public enum AbilityInteraction
    {
        None = 0,
        Reverberation = 1,
        Resonance = 2,
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Player))]
    public abstract class PlayerAbilities : MonoBehaviour
    {
        private Player _player;

        protected Player Player
        {
            get
            {
                if (_player == null) _player = GetComponent<Player>();
                return _player;
            }
        }

        protected bool IgnoreCooldowns => Player.Session != null && Player.Session.Debug.ForPlayer(Player).NoCooldowns;

        // reset deadlines only; active actions, resources and combo progression keep their normal owners.
        public virtual void ClearCooldowns() { }

        // unsupported slots default to a disabled icon; concrete instruments expose their own live state.
        public virtual PlayerAbilityState GetAbilityState(PlayerAbility ability) => default;
        public virtual PlayerAbilityStats GetAbilityStats(PlayerAbility ability) => default;
        // read only, used by the HUD and attack visuals
        public virtual ResonatingAttack GetResonanceAttack(PlayerAbility ability) => null;
        protected virtual bool ResonanceInputAvailable(PlayerAbility ability) =>
            ability == PlayerAbility.Defensive ? Player.CanUseDefensive : Player.CanUseAbilities;
        public bool IsResonanceReady(PlayerAbility ability)
        {
            var state = GetAbilityState(ability);
            return GetResonanceAttack(ability) != null && (GetReadyInteractions(ability) & AbilityInteraction.Resonance) != 0
                && state.Supported && (state.MaxCharges > 0 ? state.Charges > 0 : state.Remaining <= 0f)
                && ResonanceInputAvailable(ability);
        }
        public bool HasCompatibleReverberation(PlayerAbility ability)
        {
            if (!IsResonanceReady(ability)) return false;
            var attack = GetResonanceAttack(ability);
            foreach (var field in Reverberation.Active)
                if (field.IsAvailable && field.Creator != Player && attack.Accepts(field.Effect)) return true;
            return false;
        }

        // presentation reads the owning ability's actual clock and accepted hits.
        internal virtual (float Elapsed, float Remaining) DefensiveWindow => default;
        internal event System.Action DefensiveContact;
        internal event System.Action DefensivePresentationReset;
        protected void ReportDefensiveContact() => DefensiveContact?.Invoke();

        public virtual AbilityInteraction GetReadyInteractions(PlayerAbility ability) => AbilityInteraction.None;

        // encounter boundary: stop whatever is running and start the fight with everything ready.
        // Override to also reset instrument resources that should not carry between fights.
        public virtual void ResetForEncounter()
        {
            Cancel();
            ClearCooldowns();
            DefensivePresentationReset?.Invoke();
        }

        public bool BlocksMovement { get; protected set; }
        public bool BlocksDodge { get; protected set; }
        public bool BlocksAbilities { get; protected set; }
        public virtual bool BlocksDefensive => BlocksAbilities;
        public virtual float MovementSpeedMultiplier => 1f;
        public virtual Vector3 GetMovementVelocity(Vector3 desiredVelocity, float deltaTime) => desiredVelocity;
        public virtual PlayerAttackPhase AnimationPhase => PlayerAttackPhase.None;
        internal virtual bool CanInterruptAttack => false;
        internal virtual void InterruptAttack() => Cancel();
        internal virtual void InterruptForDamage() => Cancel();
        internal virtual bool TryParryHit(Vector3 incomingFrom) => false;
        // the active parry shield, for attacks that check it as they move (see ParryShield and IParryable).
        internal virtual bool TryGetParryShield(out ParryShield shield)
        {
            shield = default;
            return false;
        }
        // an attack was stopped or turned harmless by this player's shield at point.
        internal virtual void ParryAt(Vector3 point) { }

        protected virtual void OnDisable()
        {
            Cancel();
            DefensivePresentationReset?.Invoke();
            BlocksMovement = false;
            BlocksDodge = false;
            BlocksAbilities = false;
        }

        // called while held; implementations return false until their own cooldown permits activation.
        public abstract bool TryUsePrimary();
        public abstract bool TryUseSecondary();
        public abstract bool TryUseDefensive();
        public abstract bool TryUseSpecial();

        // stop active attacks and release restrictions; already-spent cooldowns can remain.
        public abstract void Cancel();
    }
}
