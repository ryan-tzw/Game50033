namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    public readonly struct ResonanceActivation
    {
        public readonly Reverberation Reverberation;
        public readonly ReverberationEffect Effect;
        public readonly Player Creator;
        public readonly Player Resonator;
        public readonly ResonatingAttack Attack;
        public readonly float Strength;
        internal readonly float SustainDamageMultiplier;
        public readonly Vector3 Position;
        public readonly Vector3 AttackContact;

        internal ResonanceActivation(Reverberation reverberation, ResonatingAttack attack, Vector3 attackContact)
        {
            Reverberation = reverberation;
            Effect = reverberation.Effect;
            Creator = reverberation.Creator;
            Resonator = attack.SourcePlayer;
            Attack = attack;
            Strength = reverberation.Strength;
            SustainDamageMultiplier = reverberation.SustainDamageMultiplier;
            Position = reverberation.Volume.transform.TransformPoint(reverberation.Volume.center);
            AttackContact = attackContact;
        }

        // keep creator and strength after the consumed REV is destroyed
        internal ResonanceActivation(in ResonanceActivation original, Vector3 position)
        {
            Reverberation = original.Reverberation;
            Effect = original.Effect;
            Creator = original.Creator;
            Resonator = original.Resonator;
            Attack = original.Attack;
            Strength = original.Strength;
            SustainDamageMultiplier = original.SustainDamageMultiplier;
            Position = position;
            AttackContact = original.AttackContact;
        }
    }

    public static class ResonanceResolver
    {
        public static event Action<ResonanceActivation> Activated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            Activated = null;
        }

        public static bool TryActivate(Reverberation reverberation, ResonatingAttack attack)
        {
            if (!CanActivate(reverberation, attack) || attack.HitVolume is not SphereCollider sphere) return false;
            var center = sphere.transform.TransformPoint(sphere.center);
            var scale = sphere.transform.lossyScale;
            var radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            return ReverberationOverlap.OverlapsSweep(reverberation, center, center, radius, Camera.main)
                && Consume(reverberation, attack, center);
        }

        internal static void ActivateAlongSweep(ResonatingAttack attack, Vector3 start, Vector3 end, float radius)
        {
            var fields = Reverberation.Active;
            if (fields.Count == 0 || !attack.IsReady) return;
            var camera = Camera.main;
            while (attack.IsReady)
            {
                Reverberation first = null;
                var firstFraction = 1f;
                var entryMeasured = false;
                for (var i = 0; i < fields.Count; i++)
                {
                    var field = fields[i];
                    if (!CanActivate(field, attack)
                        || !ReverberationOverlap.OverlapsSweep(field, start, Vector3.Lerp(start, end, firstFraction), radius, camera))
                        continue;

                    // only measure the entry when more than one field lies on this step.
                    if (first != null && !entryMeasured)
                    {
                        firstFraction = EntryFraction(first, firstFraction);
                        entryMeasured = true;
                    }
                    var fraction = first == null ? firstFraction : EntryFraction(field, firstFraction);
                    if (first == null || fraction < firstFraction)
                    {
                        first = field;
                        firstFraction = fraction;
                    }
                }
                if (first == null) return;
                if (!entryMeasured) firstFraction = EntryFraction(first, firstFraction);
                if (!Consume(first, attack, Vector3.Lerp(start, end, firstFraction))) return;
            }

            float EntryFraction(Reverberation field, float limit)
            {
                if (ReverberationOverlap.OverlapsSweep(field, start, start, radius, camera)) return 0f;
                var lower = 0f;
                for (var i = 0; i < 10; i++)
                {
                    var middle = (lower + limit) * 0.5f;
                    if (ReverberationOverlap.OverlapsSweep(field, start, Vector3.Lerp(start, end, middle), radius, camera))
                        limit = middle;
                    else
                        lower = middle;
                }
                return limit;
            }
        }

        internal static bool TryActivateTriangle(Reverberation field, ResonatingAttack attack,
            Vector3 tip, Vector3 left, Vector3 right, Camera camera)
        {
            return CanActivate(field, attack) && ReverberationOverlap.OverlapsTriangle(field, tip, left, right, camera)
                && Consume(field, attack, tip);
        }

        internal static void ActivateInGroundCircle(ResonatingAttack attack, Vector3 centre, float radius)
        {
            if (attack.IsReady)
            {
                var outline = new Vector3[48];
                for (var i = 0; i < outline.Length; i++)
                {
                    var angle = i * 2f * Mathf.PI / outline.Length;
                    outline[i] = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                }
                attack.ShowAreaAccent(outline);
            }
            var activeFields = Reverberation.Active;
            if (!attack.IsReady || activeFields.Count == 0) return;

            // a reaction may change the live list; only fields present at this impact belong to the smash.
            var fields = new List<Reverberation>(activeFields);
            foreach (var field in fields)
            {
                if (CanActivate(field, attack) && ReverberationOverlap.OverlapsGroundCircle(field, centre, radius))
                    Consume(field, attack, centre);
            }
        }

        private static bool CanActivate(Reverberation reverberation, ResonatingAttack attack)
        {
            return reverberation != null && attack != null && reverberation.IsAvailable && attack.IsReady
                && reverberation.Creator != attack.SourcePlayer && attack.Accepts(reverberation.Effect)
                && attack.CanHit(reverberation.Volume);
        }

        private static bool Consume(Reverberation reverberation, ResonatingAttack attack, Vector3 attackContact)
        {
            var activation = new ResonanceActivation(reverberation, attack, attackContact);
            if (!reverberation.TryConsume())
            {
                return false;
            }

            activation.Effect.Execute(in activation);
            Activated?.Invoke(activation);
            return true;
        }
    }
}
