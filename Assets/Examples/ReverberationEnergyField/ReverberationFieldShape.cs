namespace Game50033.Examples
{
    using System;
    using UnityEngine;

    public enum ReverberationFieldShapeKind { LegacyEllipse, Circle, AnnularSector, Capsule }

    // a geometry snapshot in field-root local XZ units, independent of shared appearance tuning.
    [Serializable]
    public struct ReverberationFieldShape
    {
        internal static ReverberationFieldShape Circle(float radius) => new()
        {
            kind = ReverberationFieldShapeKind.Circle,
            outerRadius = Mathf.Max(.01f, radius),
            stretchFactor = 1f
        };

        internal static ReverberationFieldShape Capsule(Vector3 direction, float width, float length) => new()
        {
            kind = ReverberationFieldShapeKind.Capsule,
            direction = new Vector2(direction.x, direction.z),
            outerRadius = width * .5f,
            halfLength = length * .5f,
            stretchFactor = 1f
        };

        public ReverberationFieldShapeKind kind;
        public Vector2 origin;
        public Vector2 direction;
        [Min(0f)] public float innerRadius;
        [Min(0.01f)] public float outerRadius;
        [Range(0f, 360f)] public float sweepAngle;
        [Min(0f)] public float halfLength;
        public Vector2 stretchAxis;
        [Min(1f)] public float stretchFactor;
    }
}
