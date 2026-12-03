namespace Game50033
{
    using UnityEditor;
    using UnityEditor.UIElements;
    using UnityEngine.UIElements;

    [CustomEditor(typeof(Boss3Tuning)), CanEditMultipleObjects]
    internal sealed class Boss3TuningEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var section = root;
            var property = serializedObject.GetIterator();
            var enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                var heading = property.name switch
                {
                    nameof(Boss3Tuning.beamDamage) => "Bouncing Arc",
                    nameof(Boss3Tuning.refractionAngle) => "Bouncing Arc Refraction",
                    nameof(Boss3Tuning.ricochetNetworkAnchorCount) => "Bouncing Arc Ricochet Network",
                    nameof(Boss3Tuning.sparkDamage) => "Homing Spark",
                    nameof(Boss3Tuning.spiralCloseRange) => "Spiral Surge",
                    nameof(Boss3Tuning.spiralKunaiShotCount) => "Spiral Surge+",
                    nameof(Boss3Tuning.knifeBlastDamage) => "Electric Knives",
                    nameof(Boss3Tuning.knifeRecallWarningDuration) => "Recall and Overload",
                    nameof(Boss3Tuning.knifeTargetingDuration) => "Electric Knives Targeting",
                    nameof(Boss3Tuning.chainLinkCount) => "Kunai Tethers",
                    nameof(Boss3Tuning.lightningDashWarningDuration) => "Lightning Dash",
                    nameof(Boss3Tuning.stormWheelSpokeCount) => "Storm Wheel",
                    nameof(Boss3Tuning.stormWheelKunaiSpokesPerAnchor) => "Storm Wheel+",
                    nameof(Boss3Tuning.staticGridWindup) => "Static Grid",
                    _ => null
                };
                if (heading != null)
                {
                    var foldout = new Foldout
                    {
                        text = heading,
                        value = false,
                        viewDataKey = property.name
                    };
                    root.Add(foldout);
                    section = foldout;
                }

                var field = new PropertyField(property.Copy());
                if (property.name == "m_Script") field.SetEnabled(false);
                section.Add(field);
            }

            return root;
        }
    }
}
