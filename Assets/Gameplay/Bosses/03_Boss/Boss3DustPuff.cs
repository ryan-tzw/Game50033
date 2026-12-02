using UnityEngine;

namespace Game50033
{
    internal static class Boss3DustPuff
    {
        internal const int CornerCount = 6;

        private static readonly Vector2[] Corners =
        {
            new(-0.5f, -0.12f), new(-0.28f, 0.31f), new(0.12f, 0.45f),
            new(0.47f, 0.16f), new(0.42f, -0.29f), new(-0.17f, -0.41f)
        };

        internal static Vector2 GetCorner(int index) => Corners[index];

        internal static Mesh CreateMesh()
        {
            var vertices = new Vector3[CornerCount + 1];
            var triangles = new int[CornerCount * 3];
            for (var i = 0; i < CornerCount; i++)
            {
                vertices[i + 1] = Corners[i];
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % CornerCount + 1;
            }

            var mesh = new Mesh { name = "Dust Puff", vertices = vertices, triangles = triangles };
            return mesh;
        }
    }
}
