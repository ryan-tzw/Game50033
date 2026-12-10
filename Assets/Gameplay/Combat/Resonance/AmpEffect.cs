namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Resonance/Amp Effect", fileName = "AmpEffect")]
    public sealed class AmpEffect : ReverberationEffect
    {
        [SerializeField, Min(1f)] private float damageMultiplier = 1.5f;

        internal override ReverberationGlyph Glyph => ReverberationGlyph.Amp;

        internal override void Execute(in ResonanceActivation activation)
        {
            bool first = activation.Attack.DamageMultiplier <= 1f && damageMultiplier > 1f;
            activation.Attack.ApplyAmp(damageMultiplier, activation.HitSource);
            if (!first || !ResonanceActivationVisual.IsAvailable(Visuals)) return;
            if (activation.Attack.AreaReplay is { } area) area.PresentAmpIgnition(Visuals);
            else activation.Attack.GetComponent<ResonanceAttackAccent>()?.Amplify(Visuals, activation.AttackDirection);
        }
    }
}
