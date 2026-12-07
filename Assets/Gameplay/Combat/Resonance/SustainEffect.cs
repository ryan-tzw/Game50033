namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Resonance/Sustain Effect", fileName = "SustainEffect")]
    public sealed class SustainEffect : ReverberationEffect
    {
        [SerializeField, Min(0.01f)] private float explosionRadius = 0.6f;
        [SerializeField, Min(0f)] private float explosionDamage = 0.5f;
        [SerializeField] private LayerMask explosionHitMask = ~0;
        [SerializeField] private SustainField lingeringFieldPrefab;
        [SerializeField] private GameObject explosionVisualPrefab;
        [SerializeField, Min(0.01f)] private float explosionVisualLifetime = 0.2f;

        public bool IsConfigured
        {
            get
            {
                if (lingeringFieldPrefab == null || !lingeringFieldPrefab.enabled)
                {
                    return false;
                }

                if (!lingeringFieldPrefab.gameObject.activeSelf)
                {
                    return false;
                }

                return lingeringFieldPrefab.GetComponentInChildren<Reverberation>(true) == null;
            }
        }

        internal override ReverberationGlyph Glyph => ReverberationGlyph.Sustain;

        internal override void Execute(in ResonanceActivation activation)
        {
            if (IsConfigured && activation.Attack.TryCarrySustain(in activation))
            {
                Log(in activation, "attached to projectile");
                return;
            }
            Deploy(in activation, "immediate local activation");
        }

        internal void Deploy(in ResonanceActivation activation, string reason)
        {
            if (!IsConfigured)
            {
                Debug.LogError(
                    "not configured",
                    this);
                return;
            }

            if (activation.Creator == null || activation.Resonator == null) return;
            Log(in activation, $"deployed ({reason})");
            if (reason == "enemy impact") Visuals?.PlayDeliveryFlash(activation.Position);

            if (explosionVisualPrefab != null && (Visuals == null || !Visuals.UnifiedEnabled))
            {
                var visual = Instantiate(explosionVisualPrefab, activation.Position, Quaternion.identity);
                Destroy(visual, Mathf.Max(0.01f, explosionVisualLifetime));
            }

            ApplyExplosionDamage(in activation);

            // Keep the field separate so consuming the REV does not remove it.
            var field = Instantiate(lingeringFieldPrefab, activation.Position, Quaternion.identity);
            field.Initialize(activation.Creator, activation.Resonator, activation.Strength, Visuals, activation.SustainDamageMultiplier);
        }

        private void Log(in ResonanceActivation activation, string message)
        {
            if (activation.Resonator != null && activation.Resonator.Session?.Debug is { ShowReverberationAreas: true })
                Debug.Log($"RES {name}: Sustain {message} at {activation.Position}", activation.Attack);
        }

        private void ApplyExplosionDamage(in ResonanceActivation activation)
        {
            var attacker = activation.Resonator.gameObject;
            var targets = new HashSet<IHittable>();
            var damageRadius = explosionRadius * activation.Strength;
            if (explosionDamage > 0f)
                activation.Resonator.Session?.Debug.RecordAttack(
                    DebugAttackSnapshot.Capsule(activation.Position, activation.Position, damageRadius, reverberation: true));
            var hits = Physics.OverlapSphere(
                activation.Position,
                damageRadius,
                explosionHitMask,
                QueryTriggerInteraction.Ignore);

            foreach (var hit in hits)
            {
                if (hit == null)
                {
                    continue;
                }

                var target = hit.GetComponentInParent<IHittable>();
                if (target == null || !targets.Add(target))
                {
                    continue;
                }

                var direction = hit.bounds.center - activation.Position;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;

                if (explosionDamage > 0f)
                {
                    var dealt = explosionDamage * activation.Strength * activation.SustainDamageMultiplier;
                    target.TakeHit(new HitInfo(attacker, dealt, direction, resonanceDamage: dealt, resonanceKind: ResonanceHitKind.SustainImpact));
                }
            }
        }
    }
}
