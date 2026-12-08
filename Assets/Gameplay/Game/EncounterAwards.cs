namespace Game50033
{
    using System;
    using System.Collections.Generic;

    internal enum EncounterAward
    {
        Bandmate = 0, LastStand = 1, Untouchable = 2, InHarmony = 3, Versatile = 4,
        BestSetup = 5, MostResonances = 6, AllRounder = 7, Quickstep = 8, StillStanding = 9, MostHealth = 10
    }

    internal static class EncounterAwards
    {
        private static readonly (string Title, string Icon, string Tooltip)[] Definitions =
        {
            ("Bandmate", "music-2", "Every instrument matters. Thanks for being part of the band!"),
            ("Last Stand", "shield-alert", "You kept the band alive as the last one standing until a bandmate revived or the boss was defeated!"),
            ("Untouchable", "shield-check", "Not a single scratch! You won the encounter without taking damage."),
            ("In Harmony", "handshake", "Perfect harmony! You achieved Resonance with every other bandmate."),
            ("Versatile", "layers", "A varied performance! You activated at least three different types of Reverberations."),
            ("Best Setup", "music", "You set the stage for your bandmates by creating the most Reverberations that they successfully activated!"),
            ("Most Resonances", "audio-waveform", "You brought the band together by activating the most Reverberations created by your bandmates!"),
            ("All-Rounder", "repeat-2", "You played both parts beautifully, activating a bandmate's Reverberation and having one of your own activated!"),
            ("Quickstep", "chevrons-right", "Light on your feet! You performed the most successful dodges against incoming attacks."),
            ("Still Standing", "heart-pulse", "You held your ground from the first note to the last, winning without ever being downed!"),
            ("Most HP Left", "heart", "You finished strong with the most health remaining!")
        };

        internal static (string Title, string Icon, string Tooltip) Definition(EncounterAward award) => Definitions[(int)award];

        internal static Dictionary<int, EncounterAward> Assign(IReadOnlyDictionary<int, EncounterAwardStats.Entry> entries, bool victory)
        {
            var awards = new Dictionary<int, EncounterAward>(victory ? entries.Count : 0);
            if (!victory) return awards;

            var bestSetup = UniqueBest(entries, entry => entry.Setups);
            var mostResonances = UniqueBest(entries, entry => entry.Resonances);
            var quickstep = UniqueBest(entries, entry => entry.Dodges);
            var mostHealth = UniqueBest(entries, entry => entry.RemainingHealth);
            foreach (var (slot, entry) in entries)
            {
                var award = EncounterAward.Bandmate;
                if (entries.Count >= 2 && entry.LastStand) award = EncounterAward.LastStand;
                else if (entry.DamageReceived == 0) award = EncounterAward.Untouchable;
                else if (entries.Count >= 3 && entry.Partners.Count == entries.Count - 1) award = EncounterAward.InHarmony;
                else if (entry.Types.Count >= 3) award = EncounterAward.Versatile;
                else if (slot == bestSetup) award = EncounterAward.BestSetup;
                else if (slot == mostResonances) award = EncounterAward.MostResonances;
                else if (entry.Setups > 0 && entry.Resonances > 0) award = EncounterAward.AllRounder;
                else if (slot == quickstep) award = EncounterAward.Quickstep;
                else if (entry.Downings == 0) award = EncounterAward.StillStanding;
                else if (slot == mostHealth) award = EncounterAward.MostHealth;
                awards.Add(slot, award);
            }
            return awards;
        }

        private static int? UniqueBest(IReadOnlyDictionary<int, EncounterAwardStats.Entry> entries, Func<EncounterAwardStats.Entry, int> score)
        {
            if (entries.Count < 2) return null;
            int best = 0;
            int? winner = null;
            foreach (var (slot, entry) in entries)
            {
                var value = score(entry);
                if (value == best) winner = null;
                else if (value > best)
                {
                    best = value;
                    winner = slot;
                }
            }
            return winner;
        }
    }
}
