namespace Game50033
{
    using UnityEngine;

    // for tracking where a hit came from
    public enum ResonanceHitKind { None, Amplification, Replay, Burst, SustainImpact, SustainField }

    public readonly struct HitInfo
    {
        public readonly GameObject Attacker;
        public readonly float Damage;
        public readonly Vector3 Direction;
        public readonly float ResonanceDamage;
        public readonly ResonanceHitKind ResonanceKind;
        internal readonly ResonanceHitSource ResonanceSource;

        public HitInfo(GameObject attacker, float damage, Vector3 direction, float resonanceDamage = 0f, ResonanceHitKind resonanceKind = ResonanceHitKind.None)
            : this(attacker, damage, direction, resonanceDamage, resonanceKind, null) { }

        internal HitInfo(GameObject attacker, float damage, Vector3 direction, float resonanceDamage,
            ResonanceHitKind resonanceKind, ResonanceHitSource resonanceSource)
        {
            Attacker = attacker;
            var player = attacker != null ? attacker.GetComponentInParent<Player>() : null;
            var debug = player != null ? player.Session?.Debug : null;
            var multiplier = debug != null ? debug.ForPlayer(player).DamageMultiplier : 1f;
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 1f)
                multiplier = debug?.PlayerDamageMultiplier ?? 1;
            multiplier = Mathf.Clamp(multiplier, 1f, DebugState.MaxPlayerDamageMultiplier);
            Damage = damage * multiplier;
            Direction = direction;
            ResonanceDamage = resonanceDamage * multiplier;
            ResonanceKind = resonanceDamage > 0f ? resonanceKind : ResonanceHitKind.None;
            ResonanceSource = ResonanceKind != ResonanceHitKind.None ? resonanceSource : null;
        }

        internal static HitInfo FromResonatingAttack(GameObject attacker, float damage, Vector3 direction,
            float unboostedDamage, bool isReplay, ResonanceHitSource resonanceSource) =>
            new(attacker, damage, direction, isReplay ? damage : Mathf.Max(0f, damage - unboostedDamage),
                isReplay ? ResonanceHitKind.Replay : ResonanceHitKind.Amplification, resonanceSource);
    }

    /// <summary>
    /// Anything a player attack can hit (dummies, enemies, breakables...).
    /// </summary>
    public interface IHittable
    {
        /// <summary>
        /// Applies a hit and returns the damage it actually dealt after this target's own modifiers (e.g. a boss's
        /// Discordance resistance), not capped by the health left; 0 when the hit was ignored. Use the result for
        /// damage numbers so they show what landed.
        /// </summary>
        float TakeHit(in HitInfo hit);
    }
}
