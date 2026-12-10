namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    // the arc that stops attacks while a player parries: part of a circle of Radius around Center, covering
    // HalfAngle either side of Forward. Flat in the ground plane. Gameplay only; presentation draws its own shield.
    public readonly struct ParryShield
    {
        public readonly Vector3 Center;
        public readonly Vector3 Forward;
        public readonly float HalfAngle;
        public readonly float Radius;

        public ParryShield(Vector3 center, Vector3 forward, float halfAngle, float radius)
        {
            Center = center;
            forward.y = 0f;
            Forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            HalfAngle = halfAngle;
            Radius = radius;
        }

        // true when something moving from `from` to `to` meets the front of the shield while heading toward the
        // player. A move that starts inside the front of the shield counts at its start, so nothing slips through
        // by spawning or being walked into there. fraction is how far along the move (0..1) the contact happens;
        // point lies on the shield, at the mover's height.
        public bool TryIntersect(Vector3 from, Vector3 to, float padding, out float fraction, out Vector3 point)
        {
            fraction = 0f;
            point = default;
            var offset = Flat(from - Center);
            var move = Flat(to - from);
            var moveSquared = move.sqrMagnitude;
            if (moveSquared < 0.00000001f) return false;

            var reach = Radius + Mathf.Max(0f, padding);
            var outside = offset.sqrMagnitude - reach * reach;
            var approach = Vector3.Dot(offset, move);
            float t;
            if (outside <= 0f)
            {
                if (approach >= 0f) return false;
                t = 0f;
            }
            else
            {
                var discriminant = approach * approach - moveSquared * outside;
                if (approach >= 0f || discriminant < 0f) return false;
                t = (-approach - Mathf.Sqrt(discriminant)) / moveSquared;
                if (t > 1f) return false;
            }

            var contact = offset + move * t;
            if (contact.sqrMagnitude < 0.00000001f) contact = -move;
            if (Vector3.Angle(Forward, contact) > HalfAngle) return false;
            fraction = t;
            point = Center + contact.normalized * Radius;
            point.y = Mathf.Lerp(from.y, to.y, t);
            return true;
        }

        // the first parry shield among these players that a move meets, for attacks that sweep their own path.
        public static bool TryFindFirst(IReadOnlyList<Player> players, Vector3 from, Vector3 to, float padding,
            out Player parrier, out float fraction, out Vector3 point)
        {
            parrier = null;
            fraction = float.PositiveInfinity;
            point = default;
            if (players == null) return false;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (!player || !player.Abilities || !player.Abilities.TryGetParryShield(out var shield)) continue;
                if (!shield.TryIntersect(from, to, padding, out var t, out var contact) || t >= fraction) continue;
                parrier = player;
                fraction = t;
                point = contact;
            }
            return parrier;
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }
    }
}
