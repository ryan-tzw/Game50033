namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Presentation for held cymbals: each cymbal anchor gets a child plate, a double-sided quad with the face-on
    /// cymbal art, turned in 3D so the angled camera shows it foreshortened. Owned and driven by
    /// <see cref="CymbalsWeaponVisual"/>.
    /// </summary>
    public sealed class CymbalPlates
    {
        private readonly CymbalsTuning _tuning;
        private readonly Plate _left;
        private readonly Plate _right;
        private static Mesh _quad;
        private static Material _frontSource;
        private static Material _front;
        private static int _frontSynced = -1;
        private Vector3 _body;
        private Vector3 _view = Vector3.forward;
        private const string SpriteName = "Plate";

        private sealed class Plate
        {
            public Transform Anchor;
            public GameObject Sprite;
            public Quaternion Rotation = Quaternion.identity;
            public bool Placed;
        }

        public CymbalPlates(CymbalsTuning tuning, Transform left, Transform right)
        {
            _tuning = tuning;
            _left = Adopt(left);
            _right = Adopt(right);
        }

        // plates live as anchor children, so they outlive this plain object (e.g. a script reload in play mode);
        // reuse them instead of leaving an orphan that nothing hides or resizes.
        private static Plate Adopt(Transform anchor)
        {
            var plate = new Plate { Anchor = anchor };
            if (anchor == null) return plate;
            var sprite = anchor.Find(SpriteName);
            if (sprite != null) plate.Sprite = sprite.gameObject;
            return plate;
        }

        public bool Active => _tuning.plates.style != CymbalsTuning.PlateStyle.FloatingSprite;

        public void Hide()
        {
            SetShown(_left, false);
            SetShown(_right, false);
            _left.Placed = _right.Placed = false;
        }

        /// <summary>Turns both plates toward their target normals; spin turns the right plate about its own normal.</summary>
        public void Apply(Vector3 leftNormal, Vector3 rightNormal, float rightSpin, Vector3 hint, Vector3 body, Vector3 view, float deltaTime)
        {
            _body = body;
            _view = view;
            var blend = 1f - Mathf.Exp(-_tuning.plates.rotationSharpness * deltaTime);
            Place(_left, leftNormal, 0f, hint, blend);
            Place(_right, rightNormal, rightSpin, hint, blend);
        }

        private void Place(Plate plate, Vector3 normal, float spin, Vector3 hint, float blend)
        {
            if (plate.Anchor == null) return;
            Ensure(plate);
            SetShown(plate, true);
            if (plate.Sprite == null) return;
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.forward;
            normal.Normalize();
            // keep the plate's "up" stable: world up, or the hint when the plate lies flat.
            var up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.95f ? hint : Vector3.up;
            var target = Quaternion.LookRotation(normal, up);
            plate.Rotation = plate.Placed ? Quaternion.Slerp(plate.Rotation, target, blend) : target;
            plate.Placed = true;
            var world = plate.Rotation * Quaternion.AngleAxis(spin, Vector3.forward);
            // the anchor carries the swing scale pops; size the child so the guard pose is exactly the plate diameter.
            var scale = _tuning.plates.diameter / Mathf.Max(0.01f, _tuning.weapon.spriteScale);
            plate.Sprite.transform.rotation = world;
            plate.Sprite.transform.localScale = Vector3.one * scale;
            // like the guitar: a plate nearer the camera than the body draws over the character (queue 2500).
            var inFront = Vector3.Dot(plate.Anchor.position - _body, _view) < 0f;
            var renderer = plate.Sprite.GetComponent<MeshRenderer>();
            var material = inFront ? Front(_tuning.plates.spriteMaterial) : _tuning.plates.spriteMaterial;
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
        }

        private void Ensure(Plate plate)
        {
            var settings = _tuning.plates;
            if (plate.Sprite == null && settings.spriteMaterial != null)
                plate.Sprite = Create(plate.Anchor, SpriteName, Quad(), settings.spriteMaterial, settings.spriteLayer);
        }

        private static Material Front(Material source)
        {
            if (_front == null || _frontSource != source)
            {
                _front = new Material(source) { name = source.name + " (Front)", renderQueue = 2500 };
                _frontSource = source;
            }
            else if (_frontSynced != Time.frameCount)
            {
                // follow Inspector edits to the source material; the copy only differs by its queue.
                _front.CopyPropertiesFromMaterial(source);
                _front.renderQueue = 2500;
            }
            _frontSynced = Time.frameCount;
            return _front;
        }

        private static void SetShown(Plate plate, bool shown)
        {
            if (plate.Sprite != null && plate.Sprite.activeSelf != shown) plate.Sprite.SetActive(shown);
        }

        private static GameObject Create(Transform parent, string name, Mesh mesh, Material material, string layerName)
        {
            var layer = LayerMask.NameToLayer(layerName);
            var go = new GameObject(name) { layer = layer < 0 ? parent.gameObject.layer : layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // a unit quad in the XY plane, one face towards +Z and one towards -Z (back face mirrored).
        private static Mesh Quad()
        {
            if (_quad != null) return _quad;
            var mesh = new Mesh { name = "Cymbal Plate Quad" };
            var v = new[]
            {
                new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f),
                new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f),
            };
            mesh.vertices = v;
            mesh.uv = new[]
            {
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1),
            };
            mesh.normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            };
            // clockwise seen from the side each face points to (Unity's front face).
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            mesh.RecalculateBounds();
            _quad = mesh;
            return mesh;
        }
    }
}
