namespace Game50033
{
    using System;

    /// <summary>
    /// The short list of things an encounter may know about any boss, whichever boss script it is:
    /// whether it is beaten, what each hit actually did, and which phase it is in.
    /// The EncounterManager listens to these to decide victory, credit damage to players and pick
    /// the Discordance fill rate, and hands the boss the players it may target.
    /// Everything else about the boss stays inside the boss.
    /// </summary>
    public interface IEncounterBoss
    {
        /// <summary>
        /// The encounter's live list of players who can be targeted (joined, active, not downed). The encounter
        /// keeps the same list object up to date, so the boss reads it rather than copying it once.
        /// </summary>
        void SetTargets(System.Collections.Generic.IReadOnlyList<Player> livingPlayers);

        void StartEncounter(int playerCount);
        void RequestEncounterCancellation();

        /// <summary>True as soon as lethal damage ends combat for this boss.</summary>
        bool IsDefeated { get; }
        bool DeathPresentationComplete { get; }

        /// <summary>Current phase, starting at 1.</summary>
        int Phase { get; }

        /// <summary>Raised once, after any death presentation and just before the boss hides.</summary>
        event Action<IEncounterBoss> Defeated;

        /// <summary>Raised for every accepted hit with the damage the boss actually lost.</summary>
        event Action<HitInfo, float> Damaged;

        /// <summary>Raised with the new phase number when the boss changes phase.</summary>
        event Action<int> PhaseChanged;
    }
}
