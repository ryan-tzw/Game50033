using UnityEngine;

namespace Game50033
{
    [DisallowMultipleComponent]
    public sealed class Boss3ArenaWallBuilder : MonoBehaviour
    {
        [SerializeField, HideInInspector] private GameObject generatedRoot;

        private MeshCollider _wallCollider;
        private Mesh _wallMesh;
        private Matrix4x4 _wallMatrix;
        private Vector3[] _wallCorners;

        public Boss3ArenaDoorway EntranceDoor => FindDoor("Entrance Door");
        public Boss3ArenaDoorway ExitDoor => FindDoor("Exit Door");
        internal bool TryGetGameplayEntrance(out Vector3 threshold, out Vector3 inward)
        {
            threshold = default;
            inward = default;
            var closed = WallCollider;
            var open = generatedRoot ? generatedRoot.transform.Find("Wall Collision With Entrance") : null;
            var opening = open ? open.GetComponent<MeshCollider>() : null;
            if (!closed || !closed.sharedMesh || !opening || !opening.sharedMesh) return false;

            var corners = opening.sharedMesh.vertices;
            // the two jambs are appended after the full ring, with four vertices per jamb.
            var firstJamb = closed.sharedMesh.vertexCount;
            if (corners.Length != firstJamb + 8) return false;
            var start = open.TransformPoint(corners[firstJamb]);
            var end = open.TransformPoint(corners[firstJamb + 4]);
            threshold = (start + end) * 0.5f;
            threshold.y = generatedRoot.transform.position.y;
            inward = Vector3.Cross(end - start, Vector3.up).normalized;
            return inward.sqrMagnitude > 0f;
        }

        private Boss3ArenaDoorway FindDoor(string name)
        {
            var child = generatedRoot ? generatedRoot.transform.Find(name) : null;
            return child ? child.GetComponent<Boss3ArenaDoorway>() : null;
        }

        public void SetEntrancePassable(bool passable)
        {
            if (!generatedRoot) return;
            var entranceRing = generatedRoot.transform.Find("Wall Collision With Entrance");
            var closedRing = generatedRoot.transform.Find("Wall Collision");
            if (!entranceRing || !closedRing) return;
            entranceRing.gameObject.SetActive(passable);
            closedRing.gameObject.SetActive(!passable);
        }

        internal MeshCollider WallCollider
        {
            get
            {
                if (!_wallCollider && generatedRoot)
                    _wallCollider = generatedRoot.transform.Find("Wall Collision")?.GetComponent<MeshCollider>();
                return _wallCollider && _wallCollider.enabled && _wallCollider.gameObject.activeInHierarchy
                    ? _wallCollider : null;
            }
        }

        internal Vector3 ConstrainToWallRing(Vector3 point, float inset, bool perimeter = false)
        {
            var corners = GetWallCorners();
            if (corners == null) return point;

            var flatPoint = new Vector3(point.x, 0f, point.z);
            var previous = InsetCorner(corners, corners.Length - 1, inset);
            var closest = flatPoint;
            var bestDistance = float.PositiveInfinity;
            var inside = true;
            for (var i = 0; i < corners.Length; i++)
            {
                var next = InsetCorner(corners, i, inset);
                var edge = next - previous;
                var offset = flatPoint - previous;
                inside &= Vector3.Cross(edge, offset).y <= 0f;
                var candidate = previous + edge * Mathf.Clamp01(Vector3.Dot(offset, edge) / edge.sqrMagnitude);
                var distance = (candidate - flatPoint).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
                previous = next;
            }

            return inside && !perimeter ? point : new Vector3(closest.x, point.y, closest.z);
        }

        internal float DistanceToWall(Vector3 point, Vector3 direction, float inset, out Vector3 inward)
        {
            var corners = GetWallCorners();
            inward = Vector3.zero;
            var distance = float.PositiveInfinity;
            if (corners == null) return distance;

            // a circular footprint touches the first wall plane its center approaches within the inset.
            var previous = corners[corners.Length - 1];
            foreach (var corner in corners)
            {
                var normal = Vector3.Cross(corner - previous, Vector3.up).normalized;
                var approach = -Vector3.Dot(direction, normal);
                if (approach > 0.00001f)
                {
                    var travel = Mathf.Max(0f, (Vector3.Dot(point - previous, normal) - inset) / approach);
                    if (travel < distance)
                    {
                        distance = travel;
                        inward = normal;
                    }
                }
                previous = corner;
            }
            return distance;
        }

        internal void CopyWallFootprintTo(System.Collections.Generic.List<Vector2> points)
        {
            var corners = GetWallCorners();
            if (corners == null) return;
            foreach (var corner in corners)
                points.Add(new Vector2(corner.x, corner.z));
        }

        private Vector3[] GetWallCorners()
        {
            var wall = WallCollider;
            if (!wall || !wall.sharedMesh) return null;
            var matrix = wall.transform.localToWorldMatrix;
            if (_wallMesh == wall.sharedMesh && _wallMatrix == matrix) return _wallCorners;

            _wallMesh = wall.sharedMesh;
            _wallMatrix = matrix;
            var vertices = _wallMesh.vertices;
            // the generator writes inner bottom/top and outer bottom/top for each corner, in ring order.
            _wallCorners = new Vector3[vertices.Length / 4];
            for (var i = 0; i < _wallCorners.Length; i++)
            {
                var corner = matrix.MultiplyPoint3x4(vertices[i * 4]);
                _wallCorners[i] = new Vector3(corner.x, 0f, corner.z);
            }
            return _wallCorners;
        }

        private static Vector3 InsetCorner(Vector3[] corners, int index, float inset)
        {
            var corner = corners[index];
            var incoming = corner - corners[(index + corners.Length - 1) % corners.Length];
            var outgoing = corners[(index + 1) % corners.Length] - corner;
            var normalA = Vector3.Cross(incoming, Vector3.up).normalized;
            var normalB = Vector3.Cross(outgoing, Vector3.up).normalized;
            return corner + (normalA + normalB) * (inset / (1f + Vector3.Dot(normalA, normalB)));
        }

#if UNITY_EDITOR

        [SerializeField] private GameObject sourceWall;
        [SerializeField, Min(0.1f)] private float radiusX = 12f;
        [SerializeField, Min(0.1f)] private float radiusZ = 8f;
        [SerializeField, Range(3, 128)] private int segmentCount = 16;
        [SerializeField, Tooltip("Angle of the first vertex around the ellipse, in degrees.")]
        private float rotationOffset;
        [SerializeField, Min(0f), Tooltip("Perpendicular distance in world units from the gameplay ring to the inside face of the visual walls.")]
        private float exteriorWallOffset;
        [SerializeField, Tooltip("Material for the floor under the space added outside the playable ring.")]
        private Material exteriorFloorMaterial;
        [SerializeField, Min(1f), Tooltip("Total depth multiplier. Adds width in the middle while keeping the inner and outer profiles intact.")]
        private float wallDepthScale = 1f;
        [SerializeField, Tooltip("Fits visual wall ends to their adjacent edges. Turn off to use Wall Overlap.")]
        private bool mitreCorners = true;
        [SerializeField, Min(0f), Tooltip("Extra visual length at each end when Mitre Corners is off.")]
        private float wallOverlap = 0.1f;
        [SerializeField, Min(0.01f), Tooltip("Height in world units above the floor for the closest wall. The cut can go through or below the stripe.")]
        private float minimumForegroundHeight = 0.82f;
        [SerializeField, Tooltip("Keeps full-height foreground walls and draws them with the transparent material.")]
        private bool foregroundFade;
        [SerializeField, Tooltip("Transparent toon material used while Foreground Fade is enabled.")]
        private Material foregroundFadeMaterial;
        [SerializeField] private Camera foregroundCamera;
        [SerializeField, Min(0.01f)] private float colliderHeight = 3f;

        [SerializeField] private Boss3ArenaDoorway doorwayPrefab;
        [SerializeField, Tooltip("Zero-based wall segment. Use -1 to omit the entrance.")]
        private int entranceSegment = 6;
        [SerializeField, Tooltip("Zero-based wall segment. Use -1 to omit the exit.")]
        private int exitSegment = 1;
        [SerializeField, Min(0f), Tooltip("Clear width between the jambs in world units. Zero fits the model's original proportions to the wall segment.")]
        private float doorwayWidth;

        [SerializeField, HideInInspector] private Mesh[] generatedMeshes;
#endif
    }
}
