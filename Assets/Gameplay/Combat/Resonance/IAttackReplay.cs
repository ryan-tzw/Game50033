namespace Game50033
{
    using UnityEngine;

    // a captured damaging attack. replays do not run ability state or participate in resonance.
    internal interface IAttackReplay
    {
        void Replay(float damageMultiplier, ResonanceVisualTuning visuals, bool reprise, Color fieldTint, ResonanceHitSource hitSource);
        void PresentAmpIgnition(ResonanceVisualTuning visuals) { }
    }
}
