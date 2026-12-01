namespace Game50033
{
    using UnityEditor;
    using UnityEngine;

    internal static class Boss3PositioningGizmos
    {
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawPositioning(Boss3Controller boss, GizmoType gizmoType)
        {
            using var bossProperties = new SerializedObject(boss);
            var tuning = (Boss3Tuning)bossProperties.FindProperty("tuning").objectReferenceValue;
            var floor = (BoxCollider)bossProperties.FindProperty("arenaFloor").objectReferenceValue;
            var attacks = boss.GetComponent<BossAttacks>();
            if (!tuning || !floor || !attacks) return;

            using var attackProperties = new SerializedObject(attacks);
            var phase = Application.isPlaying ? attacks.CurrentPhase : 1;
            var deck = (AttackSet)attackProperties.FindProperty($"phase{phase}")?.objectReferenceValue;
            if (!deck) return;

            var origin = boss.transform.position;
            origin.y = floor.bounds.max.y + 0.06f;
            foreach (var entry in deck.attacks)
            {
                if (!entry.attack || entry.count <= 0) continue;
                var attack = entry.attack.GetComponent<BaseBossAttack>();
                var (label, color, dashDistance) = attack switch
                {
                    StormWheelAttack when entry.positioning.mode == BossPositioningMode.ArenaCenter =>
                        ("Storm Wheel", new Color(0.45f, 0.85f, 1f), tuning.stormWheelDashStartDistance),
                    BouncingArcAttack when entry.positioning.mode == BossPositioningMode.ArenaPerimeter =>
                        ("Bouncing Arc", new Color(1f, 0.74f, 0.31f), tuning.beamDashStartDistance),
                    _ => (null, Color.clear, 0f)
                };
                if (label == null) continue;

                var destination = attack.GetPositioningDestination(boss, entry.positioning);
                destination.y = origin.y;
                using var colored = new Handles.DrawingScope(color);
                Handles.DrawWireDisc(destination, Vector3.up, Mathf.Max(0.05f, entry.positioning.preferredDistance));
                if (dashDistance > 0f) Handles.DrawWireDisc(destination, Vector3.up, dashDistance, 2f);
                Handles.DrawDottedLine(origin, destination, 4f);
                var distance = Vector3.Distance(origin, destination);
                var dashLabel = dashDistance > 0f ? $"Dash at {dashDistance:0.##} u" : "Dash off";
                Handles.Label(destination, $"{label}  {distance:0.00} u\n{dashLabel}  ·  Run at {tuning.runStartDistance:0.##} u");

                using var faint = new Handles.DrawingScope(new Color(color.r, color.g, color.b, 0.5f));
                if (tuning.runStartDistance > 0f) Handles.DrawWireDisc(destination, Vector3.up, tuning.runStartDistance);
                if (tuning.runStopDistance > 0f) Handles.DrawWireDisc(destination, Vector3.up, tuning.runStopDistance);
            }
        }
    }
}
