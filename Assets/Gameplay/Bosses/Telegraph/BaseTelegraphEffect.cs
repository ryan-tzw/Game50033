using UnityEngine;

namespace Game50033
{
    public struct TelegraphInfo
    {
        public Vector3 From;
        public Vector3 To;
        public float Duration;
        public float Angle;
        public float Radius;
        public float Width;
        public Vector2 SweepHalfSize;

        public TelegraphInfo(Vector3 from, Vector3 to, float duration)
        {
            From = from;
            To = to;
            Duration = duration;
            Angle = 0f;
            Radius = 0f;
            Width = 0f;
            SweepHalfSize = Vector2.zero;
        }
    }
    public abstract class BaseTelegraphEffect : MonoBehaviour
    {
        // true = one telegraph shows the whole wave (cone), so spawn it once instead of per shot
        public virtual bool CoversWholeWave => false;

        // old call still works for every attack that already uses it
        public void Begin(Vector3 from, Vector3 to, float duration) => Begin(new TelegraphInfo(from, to, duration));

        public abstract void Begin(TelegraphInfo info);

        // called every frame for homing attacks
        public virtual void SetTarget(Vector3 from, Vector3 to) { }
    }
}
