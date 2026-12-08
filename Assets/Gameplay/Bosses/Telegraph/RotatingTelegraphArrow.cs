using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal sealed class RotatingTelegraphArrow
    {
        private const int ArcSegments = 20;
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");

        private readonly LineRenderer _arc;
        private readonly LineRenderer _head;
        private readonly MaterialPropertyBlock _properties = new();

        internal RotatingTelegraphArrow(Transform parent, Material material, float width = .12f)
        {
            _arc = CreateLine(parent, material, "Rotation arc", ArcSegments + 1, width);
            _head = CreateLine(parent, material, "Rotation arrowhead", 3, width);
        }

        internal void Present(Vector3 origin, float angle, float radius, float rotationSpeed, Vector4 color)
        {
            _properties.SetFloat(TelegraphId, 1f);
            _properties.SetVector(TelegraphColorId, color);
            Present(origin, angle, radius, rotationSpeed, _properties);
        }

        internal void Present(Vector3 origin, float angle, float radius, float rotationSpeed, MaterialPropertyBlock properties)
        {
            _arc.enabled = _head.enabled = true;
            var sign = Mathf.Sign(rotationSpeed);
            var center = origin + Vector3.up * .025f;
            for (var i = 0; i <= ArcSegments; i++)
            {
                var point = Quaternion.AngleAxis(angle - sign * 125f * (1f - i / (float)ArcSegments),
                    Vector3.up) * Vector3.forward;
                _arc.SetPosition(i, center + point * radius);
            }

            var radial = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
            var tangent = Vector3.Cross(Vector3.up, radial) * sign;
            var headScale = radius / .88f;
            var tip = center + radial * radius;
            var back = tip - tangent * (.23f * headScale);
            var side = radial * (.14f * headScale);
            _head.SetPosition(0, back + side);
            _head.SetPosition(1, tip);
            _head.SetPosition(2, back - side);
            _arc.SetPropertyBlock(properties);
            _head.SetPropertyBlock(properties);
        }

        internal void Hide()
        {
            _arc.enabled = _head.enabled = false;
        }

        private static LineRenderer CreateLine(Transform parent, Material material, string name, int points, float width)
        {
            var lineObject = new GameObject(name) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            lineObject.transform.SetParent(parent, false);
            lineObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.widthMultiplier = width;
            return line;
        }
    }
}
