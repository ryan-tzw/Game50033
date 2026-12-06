namespace Game50033
{
    using UnityEngine;

    public abstract class ReverberationEffect : ScriptableObject
    {
        [SerializeField] private ResonanceVisualTuning visuals;

        internal ResonanceVisualTuning Visuals => visuals;
        internal abstract ReverberationGlyph Glyph { get; }
        internal abstract void Execute(in ResonanceActivation activation);
    }
}
