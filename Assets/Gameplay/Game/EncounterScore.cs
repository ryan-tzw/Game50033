namespace Game50033
{
    using System;
    using UnityEngine;

    internal readonly struct EncounterScore
    {
        internal const int MaxTimePoints = 50;
        internal const int MaxKnockdownPoints = 10;
        internal const int MaxHealthPoints = 40;
        internal const int MaxScore = MaxTimePoints + MaxKnockdownPoints + MaxHealthPoints;

        internal readonly bool Victory;
        internal readonly float Duration;
        internal readonly int TargetTime, Knockdowns, RemainingHealth, MaximumHealth;
        internal readonly double TimePoints, KnockdownPoints, HealthPoints;
        internal readonly int Total;

        internal string Grade => !Victory ? "F" : Total switch
        {
            >= 90 => "S",
            >= 75 => "A",
            >= 60 => "B",
            _ => "C"
        };

        internal EncounterScore(bool victory, float duration, int targetTime, int teamSize,
            int knockdowns, int downedPlayers, int remainingHealth, int maximumHealth)
        {
            Victory = victory;
            Duration = Mathf.Max(0f, duration);
            TargetTime = Mathf.Max(1, targetTime);
            Knockdowns = knockdowns;
            MaximumHealth = Mathf.Max(0, maximumHealth);
            RemainingHealth = Mathf.Clamp(remainingHealth, 0, MaximumHealth);

            TimePoints = MaxTimePoints * Math.Min(1d, TargetTime / Math.Max(Duration, .001d));
            // The first down costs that player's share; subsequent downs multiply the remainder by 0.9.
            KnockdownPoints = teamSize > 0
                ? MaxKnockdownPoints * (1d - (double)downedPlayers / teamSize) * Math.Pow(.9d, knockdowns - downedPlayers)
                : 0d;
            HealthPoints = MaximumHealth > 0 ? MaxHealthPoints * ((double)RemainingHealth / MaximumHealth) : 0d;
            Total = (int)Math.Clamp(TimePoints + KnockdownPoints + HealthPoints, 0d, MaxScore);
        }
    }
}
