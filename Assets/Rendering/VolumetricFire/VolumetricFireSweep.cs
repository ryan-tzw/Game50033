using UnityEngine;

namespace Game50033
{
    // Fixed cast origin and constant rotation let us recover the emission angle
    // and latest arrival at any world position without recording deposits.
    internal readonly struct VolumetricFireSweep
    {
        internal readonly Vector3 Centre;
        internal readonly float StartsAt;
        internal readonly Vector4 Shape; // range, half-width, angular pitch, travel speed
        internal readonly Vector4 Trail; // damaging lifetime, fade, height, relative density
        private readonly float _angle, _rotation, _duration;

        internal VolumetricFireSweep(Vector3 centre, float startsAt, float angle, float duration,
            Vector4 shape, float rotation, Vector4 trail)
        {
            Centre = centre;
            StartsAt = startsAt;
            Shape = shape;
            Trail = trail;
            _angle = angle;
            _rotation = rotation;
            _duration = duration;
        }

        internal Vector4 Timing(float now) => new(now - StartsAt, _angle, _rotation, _duration);

        internal VolumetricFireSweep StopEmitting(float now) =>
            new(Centre, StartsAt, _angle, Mathf.Clamp(now - StartsAt, 0f, _duration), Shape, _rotation, Trail);

        internal float EndsAt => StartsAt + _duration + Shape.x / Shape.w + Trail.x + Trail.y;

        internal bool Contains(Vector3 position, float now)
        {
            var delta = position - Centre;
            var radius = new Vector2(delta.x, delta.z).magnitude;
            var localTime = now - StartsAt - radius / Shape.w;
            if (radius > Shape.x || localTime < 0f) return false;

            // Keep in sync with EvaluateFireSweep in FireSweep.hlsl.
            var latest = Mathf.Min(localTime, _duration);
            var angle = radius < .0001f ? 0f : Mathf.Atan2(delta.x, delta.z);
            var lag = Mathf.Repeat(_angle + latest * _rotation - angle, Shape.z);
            var tolerance = Mathf.Asin(Mathf.Min(1f, Shape.y / Mathf.Max(.0001f, radius)));
            var insideLatest = radius <= Shape.y || Mathf.Min(lag, Shape.z - lag) <= tolerance;
            var arrival = insideLatest ? latest : latest - (lag - tolerance) / _rotation;
            return arrival >= 0f && localTime - arrival <= Trail.x;
        }
    }
}
