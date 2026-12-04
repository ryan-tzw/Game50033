namespace Game50033
{
    using System;
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Crescendo UI Theme", fileName = "CrescendoUiTheme")]
    public sealed class CrescendoUiTheme : ScriptableObject
    {
        [Serializable]
        public struct Typography
        {
            [SerializeField] private Font font;
            [SerializeField, Min(1f)] private float size;
            [SerializeField] private FontStyle style;

            public Font Font => font;
            public float Size => size;
            public FontStyle Style => style;

            internal Typography(float size)
            {
                font = null;
                this.size = size;
                style = FontStyle.Normal;
            }
        }

        [Header("Shared palette")]
        [SerializeField] private Color basePlum = new Color32(0x1c, 0x17, 0x22, 0xff);
        [SerializeField] private Color secondarySurface = new Color32(0x33, 0x2b, 0x3b, 0xff);
        [SerializeField] private Color cream = new Color32(0xf3, 0xe4, 0xcf, 0xff);
        [SerializeField] private Color coral = new Color32(0xdf, 0x8b, 0x79, 0xff);
        [SerializeField] private Color mutedText = new Color32(0xb7, 0xad, 0xbb, 0xff);

        [Header("Typography at reference resolution")]
        [SerializeField] private Typography heading = new(36f);
        [SerializeField] private Typography subheading = new(20f);
        [SerializeField] private Typography body = new(17f);
        [SerializeField] private Typography label = new(15f);
        [SerializeField] private Typography numbers = new(16f);

        public Color BasePlum => basePlum;
        public Color SecondarySurface => secondarySurface;
        public Color Cream => cream;
        public Color Coral => coral;
        public Color MutedText => mutedText;

        public Typography Heading => heading;
        public Typography Subheading => subheading;
        public Typography Body => body;
        public Typography Label => label;
        public Typography Numbers => numbers;

        internal int Revision { get; private set; }
        private void OnValidate() => Revision++;
    }
}
