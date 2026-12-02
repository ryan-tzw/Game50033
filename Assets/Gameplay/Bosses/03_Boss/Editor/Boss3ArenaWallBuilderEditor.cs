using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game50033
{
    [CustomEditor(typeof(Boss3ArenaWallBuilder))]
    internal sealed class Boss3ArenaWallBuilderEditor : Editor
    {
        private const string UndoName = "Build Boss 3 Arena Walls";
        private const float Epsilon = 0.001f;
        private string _error;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUI.BeginChangeCheck();
                DrawPropertiesExcluding(serializedObject, "m_Script");
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.SetCurrentGroupName(UndoName);
                    serializedObject.ApplyModifiedProperties();
                    if (serializedObject.FindProperty("sourceWall").objectReferenceValue) Regenerate();
                    else _error = null;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Regenerate")) Regenerate();
                    if (GUILayout.Button("Clear"))
                    {
                        ReplaceGenerated(null, Array.Empty<Mesh>());
                        _error = null;
                    }
                }
            }

            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Warning);
        }

        private void Regenerate()
        {
            var builder = (Boss3ArenaWallBuilder)target;
            var source = (GameObject)serializedObject.FindProperty("sourceWall").objectReferenceValue;
            var camera = (Camera)serializedObject.FindProperty("foregroundCamera").objectReferenceValue;
            _error = null;
            if (!source || !camera || source.transform.IsChildOf(builder.transform)
                || builder.transform.IsChildOf(source.transform) || EditorUtility.IsPersistent(builder))
            {
                _error = "Assign a source outside the builder hierarchy and a foreground camera on a scene instance.";
                return;
            }

            var towardCamera = camera.orthographic
                ? -camera.transform.forward
                : camera.transform.position - builder.transform.position;
            towardCamera.y = 0f;
            if (towardCamera.sqrMagnitude < Epsilon * Epsilon)
            {
                _error = "The camera needs a horizontal viewing direction to identify the foreground.";
                return;
            }
            towardCamera.Normalize();
            var fade = serializedObject.FindProperty("foregroundFade").boolValue;
            var fadeMaterial = (Material)serializedObject.FindProperty("foregroundFadeMaterial").objectReferenceValue;
            var transparentLayer = LayerMask.NameToLayer("PixelWorldVFX");
            if (fade && (!fadeMaterial || fadeMaterial.renderQueue < (int)RenderQueue.Transparent || transparentLayer < 0))
            {
                _error = "Assign Boss3ForegroundWall as the Foreground Fade Material before generating transparent walls.";
                return;
            }

            var visuals = new List<(MeshFilter filter, MeshRenderer renderer, Matrix4x4 toAssembly, Vector3[] vertices)>();
            var bounds = new Bounds();
            var hasBounds = false;
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var toAssembly = source.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                if (toAssembly.determinant <= Epsilon)
                {
                    _error = $"The source mesh {filter.name} needs a non-mirrored, non-degenerate transform.";
                    return;
                }

                var vertices = filter.sharedMesh.vertices;
                for (var i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = toAssembly.MultiplyPoint3x4(vertices[i]);
                    if (hasBounds) bounds.Encapsulate(vertices[i]);
                    else bounds = new Bounds(vertices[i], Vector3.zero);
                    hasBounds = true;
                }
                visuals.Add((filter, renderer, toAssembly, vertices));
            }

            var height = bounds.size.y;
            if (!hasBounds || bounds.size.x <= Epsilon || height <= 0.01f)
            {
                _error = "The source needs a wall mesh along local X.";
                return;
            }

            var radiusX = Mathf.Max(0.1f, serializedObject.FindProperty("radiusX").floatValue);
            var radiusZ = Mathf.Max(0.1f, serializedObject.FindProperty("radiusZ").floatValue);
            var count = Mathf.Clamp(serializedObject.FindProperty("segmentCount").intValue, 3, 128);
            var offset = serializedObject.FindProperty("rotationOffset").floatValue * Mathf.Deg2Rad;
            var exteriorOffset = Mathf.Max(0f, serializedObject.FindProperty("exteriorWallOffset").floatValue);
            var exteriorFloor = (Material)serializedObject.FindProperty("exteriorFloorMaterial").objectReferenceValue;
            if (exteriorOffset > 0f && !exteriorFloor)
            {
                _error = "Assign an Exterior Floor Material before moving the visual walls outward.";
                return;
            }
            var depthScale = Mathf.Max(1f, serializedObject.FindProperty("wallDepthScale").floatValue);
            var extraDepth = bounds.size.z * (depthScale - 1f);
            var mitreCorners = serializedObject.FindProperty("mitreCorners").boolValue;
            var overlap = mitreCorners ? 0f : Mathf.Max(0f, serializedObject.FindProperty("wallOverlap").floatValue);
            var minHeight = Mathf.Clamp(serializedObject.FindProperty("minimumForegroundHeight").floatValue,
                0.01f, height);
            var colliderHeight = Mathf.Max(0.01f, serializedObject.FindProperty("colliderHeight").floatValue);

            var ring = new Vector3[count];
            var outward = new Vector3[count];
            var cornerOffsets = new Vector3[count];
            var visualRing = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                var angle = offset + i * (2f * Mathf.PI / count);
                ring[i] = new Vector3(radiusX * Mathf.Cos(angle), 0f, radiusZ * Mathf.Sin(angle));
            }
            for (var i = 0; i < count; i++)
                outward[i] = Vector3.Cross(Vector3.up, ring[(i + 1) % count] - ring[i]).normalized;
            for (var i = 0; i < count; i++)
            {
                var bisector = outward[(i + count - 1) % count] + outward[i];
                cornerOffsets[i] = bisector / Vector3.Dot(bisector, outward[i]);
                visualRing[i] = ring[i] + cornerOffsets[i] * exteriorOffset;
            }

            var root = new GameObject("Generated Arena Walls");
            var meshes = new List<Mesh>();
            try
            {
                var owner = builder.transform;
                if (root.scene != builder.gameObject.scene)
                    SceneManager.MoveGameObjectToScene(root, builder.gameObject.scene);
                root.transform.SetPositionAndRotation(owner.position, Quaternion.identity);
                root.transform.SetParent(owner, true);
                if (root.transform.TransformVector(Vector3.right) != Vector3.right
                    || root.transform.TransformVector(Vector3.up) != Vector3.up
                    || root.transform.TransformVector(Vector3.forward) != Vector3.forward)
                    throw new InvalidOperationException("The builder hierarchy needs a transform that preserves world XZ and unit scale.");

                var doorwayPrefab = serializedObject.FindProperty("doorwayPrefab").objectReferenceValue as Boss3ArenaDoorway;
                var entrance = doorwayPrefab ? serializedObject.FindProperty("entranceSegment").intValue : -1;
                var exit = doorwayPrefab ? serializedObject.FindProperty("exitSegment").intValue : -1;
                var openingOverride = serializedObject.FindProperty("doorwayWidth").floatValue;
                var entranceOpening = 0f;
                if (entrance >= count || exit >= count || (entrance >= 0 && entrance == exit))
                    throw new InvalidOperationException("Choose different doorway segments within the ring, or use -1 to omit a door.");

                for (var i = 0; i < count; i++)
                {
                    var next = (i + 1) % count;
                    var start = visualRing[i];
                    var end = visualRing[next];
                    var edge = end - start;
                    var mid = (start + end) * 0.5f;
                    var gameplayMid = (ring[i] + ring[next]) * 0.5f;
                    var angleFromCentre = new Vector3(gameplayMid.x / radiusX, 0f, gameplayMid.z / radiusZ).normalized;
                    var foreground = Mathf.Max(0f, Vector3.Dot(angleFromCentre, towardCamera));
                    var transparent = fade && foreground > Epsilon;
                    var cutHeight = fade ? height : Mathf.SmoothStep(height, minHeight, foreground);
                    var rotation = Quaternion.LookRotation(-outward[i], Vector3.up);
                    var wallName = $"Wall {i + 1:00}";
                    if (i != entrance && i != exit)
                    {
                        BuildSpan(wallName, start, end, i, next, rotation, transparent, cutHeight);
                        continue;
                    }

                    var direction = edge.normalized;
                    var span = edge.magnitude + 2f * overlap;
                    var gameplayLength = Vector3.Distance(ring[i], ring[next]);
                    var opening = openingOverride > 0f ? openingOverride : (gameplayLength + 2f * overlap) * 0.6f;
                    if (opening >= gameplayLength - Epsilon)
                        throw new InvalidOperationException($"{wallName} needs room for both doorway jambs.");
                    var startMitre = mitreCorners ? Vector3.Dot(cornerOffsets[i], direction) : 0f;
                    var endMitre = mitreCorners ? Vector3.Dot(cornerOffsets[next], direction) : 0f;
                    meshes.Add(PlaceDoor(doorwayPrefab, root.transform, mid, rotation, span, height,
                        bounds.size.z, extraDepth, opening, startMitre, endMitre, i == entrance));
                    if (i == entrance) entranceOpening = opening;
                }

                if (exteriorOffset > 0f)
                    meshes.Add(BuildExteriorFloor(root.transform, ring, visualRing, cornerOffsets, exteriorFloor));

                void BuildSpan(string name, Vector3 start, Vector3 end, int startCorner, int endCorner,
                    Quaternion rotation, bool transparent, float cutHeight)
                {
                    var direction = (end - start).normalized;
                    if (startCorner >= 0) start -= direction * overlap;
                    if (endCorner >= 0) end += direction * overlap;
                    var xScale = Vector3.Distance(start, end) / bounds.size.x;
                    var startExtension = mitreCorners && startCorner >= 0
                        ? Vector3.Dot(cornerOffsets[startCorner], direction) / xScale : 0f;
                    var endExtension = mitreCorners && endCorner >= 0
                        ? Vector3.Dot(cornerOffsets[endCorner], direction) / xScale : 0f;
                    var segment = new GameObject(name).transform;
                    segment.SetParent(root.transform, false);
                    segment.localPosition = (start + end) * 0.5f;
                    segment.localRotation = rotation;
                    segment.localScale = new Vector3(xScale, 1f, 1f);

                    foreach (var (filter, renderer, toAssembly, vertices) in visuals)
                    {
                        var original = filter.sharedMesh;
                        var points = new Vector3[vertices.Length];
                        var normals = original.normals;
                        var tangents = original.tangents;
                        var normalMatrix = toAssembly.inverse.transpose;
                        for (var vertex = 0; vertex < points.Length; vertex++)
                        {
                            var p = vertices[vertex];
                            var z = p.z - bounds.max.z;
                            // the banner's flat top, bottom and ends bridge its two profiled faces.
                            if (p.z < bounds.center.z) z -= extraDepth;
                            var across = (p.x - bounds.min.x) / bounds.size.x;
                            // both ends use the same corner bisector at a given outward depth.
                            var xFromDepth = -Mathf.LerpUnclamped(startExtension, endExtension, across);
                            var xFromLength = 1f - z * (endExtension - startExtension) / bounds.size.x;
                            points[vertex] = new Vector3(p.x - bounds.center.x + z * xFromDepth, p.y - bounds.min.y, z);
                            if (normals.Length == points.Length)
                            {
                                // use the inverse transpose of the vertex deformation to keep the baked hard edges.
                                var normal = normalMatrix.MultiplyVector(normals[vertex]);
                                normal.x /= xFromLength;
                                normal.z -= xFromDepth * normal.x;
                                normals[vertex] = normal.normalized;
                            }
                            if (tangents.Length == points.Length)
                            {
                                var tangent = toAssembly.MultiplyVector((Vector3)tangents[vertex]);
                                tangent.x = xFromLength * tangent.x + xFromDepth * tangent.z;
                                tangent.Normalize();
                                tangents[vertex] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[vertex].w);
                            }
                        }

                        var clone = cutHeight < height - Epsilon
                            ? SliceWall(original, points, normals, tangents, cutHeight)
                            : Instantiate(original);
                        meshes.Add(clone);
                        clone.name = $"{segment.name} — {original.name}";
                        if (cutHeight >= height - Epsilon)
                        {
                            clone.vertices = points;
                            if (normals.Length == points.Length) clone.normals = normals;
                            if (tangents.Length == points.Length) clone.tangents = tangents;
                            clone.RecalculateBounds();
                        }

                        var visual = new GameObject(renderer.name)
                        {
                            layer = transparent ? transparentLayer : renderer.gameObject.layer
                        };
                        visual.transform.SetParent(segment, false);
                        visual.AddComponent<MeshFilter>().sharedMesh = clone;
                        var copy = visual.AddComponent<MeshRenderer>();
                        var materials = renderer.sharedMaterials;
                        if (transparent) Array.Fill(materials, fadeMaterial);
                        copy.sharedMaterials = materials;
                        copy.renderingLayerMask = renderer.renderingLayerMask;
                        copy.shadowCastingMode = transparent ? ShadowCastingMode.Off : renderer.shadowCastingMode;
                        copy.receiveShadows = renderer.receiveShadows;
                        copy.enabled = renderer.enabled;
                    }
                }

                // adjacent panels share their corner vertices so the inner collider has no seams.
                const float thickness = 0.12f;
                var collisionVertices = new Vector3[count * 4];
                for (var i = 0; i < count; i++)
                {
                    var corner = ring[i];
                    var miter = cornerOffsets[i] * thickness;
                    var index = i * 4;
                    collisionVertices[index] = corner - Vector3.up * thickness;
                    collisionVertices[index + 1] = corner + Vector3.up * colliderHeight;
                    collisionVertices[index + 2] = collisionVertices[index] + miter;
                    collisionVertices[index + 3] = collisionVertices[index + 1] + miter;
                }

                var collisionTriangles = new List<int>(count * 24);
                for (var i = 0; i < count; i++)
                    AddCollisionSpan(collisionTriangles, i * 4, (i + 1) % count * 4);
                AddCollisionMesh("Wall Collision", collisionVertices, collisionTriangles, active: true);

                if (entrance >= 0)
                {
                    var points = new List<Vector3>(collisionVertices);
                    var start = ring[entrance];
                    var end = ring[(entrance + 1) % count];
                    var center = (start + end) * 0.5f;
                    var openingOffset = (end - start).normalized * (entranceOpening * 0.5f);
                    var outer = outward[entrance] * thickness;
                    foreach (var point in new[] { center - openingOffset, center + openingOffset })
                    {
                        var bottom = point - Vector3.up * thickness;
                        var top = point + Vector3.up * colliderHeight;
                        points.AddRange(new[] { bottom, top, bottom + outer, top + outer });
                    }

                    var triangles = new List<int>((count + 1) * 24);
                    for (var i = 0; i < count; i++)
                    {
                        if (i == entrance)
                        {
                            var openingStart = collisionVertices.Length;
                            var openingEnd = openingStart + 4;
                            AddCollisionSpan(triangles, i * 4, openingStart);
                            AddCollisionSpan(triangles, openingEnd, (i + 1) % count * 4);
                            triangles.AddRange(new[]
                            {
                                openingStart, openingStart + 1, openingStart + 3,
                                openingStart, openingStart + 3, openingStart + 2,
                                openingEnd, openingEnd + 3, openingEnd + 1,
                                openingEnd, openingEnd + 2, openingEnd + 3
                            });
                        }
                        else AddCollisionSpan(triangles, i * 4, (i + 1) % count * 4);
                    }
                    AddCollisionMesh("Wall Collision With Entrance", points.ToArray(), triangles, active: false);
                }

                void AddCollisionMesh(string name, Vector3[] vertices, List<int> triangles, bool active)
                {
                    var mesh = new Mesh { name = name, vertices = vertices };
                    meshes.Add(mesh);
                    mesh.SetTriangles(triangles, 0);
                    var collider = new GameObject(name) { tag = "Wall" };
                    collider.transform.SetParent(root.transform, false);
                    collider.AddComponent<MeshCollider>().sharedMesh = mesh;
                    collider.SetActive(active);
                }
            }
            catch (Exception exception)
            {
                DestroyImmediate(root);
                foreach (var mesh in meshes) DestroyImmediate(mesh);
                _error = exception.Message;
                return;
            }

            ReplaceGenerated(root, meshes.ToArray());
        }

        private static Mesh BuildExteriorFloor(Transform root, Vector3[] inner, Vector3[] outer, Vector3[] mitres, Material material)
        {
            var count = inner.Length;
            var vertices = new Vector3[count * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[count * 6];
            for (var i = 0; i < count; i++)
            {
                // tuck the strip just below the interior floor and a little under both seams.
                var height = Vector3.down * 0.015f;
                vertices[i * 2] = inner[i] - mitres[i] * 0.03f + height;
                vertices[i * 2 + 1] = outer[i] + mitres[i] * 0.03f + height;
                for (var side = 0; side < 2; side++)
                {
                    var point = vertices[i * 2 + side];
                    uv[i * 2 + side] = new Vector2(point.x, point.z);
                }

                var next = (i + 1) % count * 2;
                var index = i * 6;
                triangles[index] = i * 2;
                triangles[index + 1] = next;
                triangles[index + 2] = next + 1;
                triangles[index + 3] = i * 2;
                triangles[index + 4] = next + 1;
                triangles[index + 5] = i * 2 + 1;
            }

            var mesh = new Mesh { name = "Exterior Arena Floor", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            var floor = new GameObject(mesh.name);
            var floorLayer = LayerMask.NameToLayer("Floor");
            if (floorLayer >= 0) floor.layer = floorLayer;
            floor.transform.SetParent(root, false);
            floor.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = floor.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        private static void AddCollisionSpan(List<int> triangles, int index, int next) =>
            triangles.AddRange(new[]
            {
                index, next, next + 1, index, next + 1, index + 1,
                index + 2, next + 3, next + 2, index + 2, index + 3, next + 3,
                index + 1, next + 1, next + 3, index + 1, next + 3, index + 3,
                index, next + 2, next, index, index + 2, next + 2
            });

        private static Mesh PlaceDoor(Boss3ArenaDoorway prefab, Transform root, Vector3 position, Quaternion rotation,
            float span, float height, float baseDepth, float extraDepth, float opening, float startMitre,
            float endMitre, bool entrance)
        {
            const float apertureRatio = 0.6f;
            const float openingTopRatio = 0.7f;
            var doorway = (Boss3ArenaDoorway)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
            doorway.gameObject.name = entrance ? "Entrance Door" : "Exit Door";
            doorway.transform.SetParent(root, false);
            doorway.transform.SetLocalPositionAndRotation(position, rotation);

            var frame = doorway.transform.Find("Frame");
            var frameFilter = frame ? frame.GetComponent<MeshFilter>() : null;
            var properties = new SerializedObject(doorway);
            var panel = properties.FindProperty("panel").objectReferenceValue as Transform;
            var panelFilter = panel ? panel.GetComponentInChildren<MeshFilter>(true) : null;
            if (!frameFilter || !frameFilter.sharedMesh || !panelFilter || !panelFilter.sharedMesh)
                throw new InvalidOperationException("Use a doorway prefab with the wide frame mesh and sliding panel.");

            var source = frameFilter.sharedMesh;
            var bounds = source.bounds;
            var points = source.vertices;
            var normals = source.normals;
            var scaleY = height / bounds.size.y;
            var scaleZ = baseDepth / bounds.size.z;
            for (var i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var x = (p.x - bounds.center.x) / bounds.size.x;
                var across = x + 0.5f;
                var z = (p.z - bounds.max.z) * scaleZ;
                if (p.z < bounds.center.z) z -= extraDepth;
                // preserve the profiled jambs while fitting the aperture and joining the neighbouring wall.
                var inOpening = Mathf.Abs(x) <= apertureRatio * 0.5f + Epsilon;
                var fitX = inOpening
                    ? x * opening / apertureRatio
                    : Mathf.Sign(x) * (opening * 0.5f
                        + (Mathf.Abs(x) - apertureRatio * 0.5f) * (span - opening) / (1f - apertureRatio));
                var xFromDepth = -Mathf.LerpUnclamped(startMitre, endMitre, across);
                points[i] = new Vector3(fitX + z * xFromDepth, (p.y - bounds.min.y) * scaleY, z);
                if (normals.Length != points.Length) continue;
                var xScale = inOpening ? opening / apertureRatio : (span - opening) / (1f - apertureRatio);
                xScale = (xScale - z * (endMitre - startMitre)) / bounds.size.x;
                var n = normals[i];
                n.x /= xScale;
                n.y /= scaleY;
                n.z = n.z / scaleZ - xFromDepth * n.x;
                normals[i] = n.normalized;
            }

            var mesh = Instantiate(source);
            mesh.name = doorway.name + " Frame";
            mesh.vertices = points;
            if (normals.Length == points.Length) mesh.normals = normals;
            mesh.RecalculateBounds();
            frameFilter.sharedMesh = mesh;
            frame.localPosition = Vector3.zero;
            frame.localScale = Vector3.one;

            var panelBounds = panelFilter.sharedMesh.bounds;
            var open = properties.FindProperty("openPosition");
            var closed = properties.FindProperty("closedPosition");
            var openPosition = open.vector3Value;
            var closedPosition = closed.vector3Value;
            // retain the full door image proportions. its excess width and height sit behind the frame and floor.
            var apertureHeight = height * openingTopRatio;
            var panelScale = Mathf.Max((opening + 0.02f) / panelBounds.size.x,
                (apertureHeight + 0.04f) / panelBounds.size.y);
            var authoredPanelHeight = panelBounds.size.y * panel.localScale.y;
            var resize = panelBounds.size.y * panelScale - authoredPanelHeight;
            panel.localScale = Vector3.one * panelScale;
            openPosition.y -= resize;
            closedPosition.y += apertureHeight - bounds.size.y * openingTopRatio - resize;
            open.vector3Value = openPosition;
            closed.vector3Value = closedPosition;
            properties.FindProperty("startsOpen").boolValue = entrance;
            properties.ApplyModifiedPropertiesWithoutUndo();
            if (entrance) doorway.Open();
            else doorway.Close();

            foreach (var instance in new UnityEngine.Object[]
                { doorway.gameObject, doorway.transform, frame, frameFilter, panel, panel.gameObject })
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);

            return mesh;
        }

        private static Mesh SliceWall(Mesh source, Vector3[] points, Vector3[] sourceNormals, Vector4[] sourceTangents, float cut)
        {
            const float weldTolerance = 0.00001f;
            // cut just below a coincident source ring so existing horizontal faces can't compete with the cap.
            while (Array.Exists(points, point => Mathf.Abs(point.y - cut) <= weldTolerance))
                cut -= 2f * weldTolerance;

            var positions = new List<Vector3>(points);
            var normals = new List<Vector3>(sourceNormals);
            var tangents = new List<Vector4>(sourceTangents);
            var colors = new List<Color>(source.colors);
            var uvs = new List<Vector4>[8];
            for (var channel = 0; channel < uvs.Length; channel++)
            {
                if (!source.HasVertexAttribute(VertexAttribute.TexCoord0 + channel)) continue;
                uvs[channel] = new List<Vector4>(points.Length);
                source.GetUVs(channel, uvs[channel]);
            }

            var crossing = new Dictionary<(int, int), int>();
            var boundary = new Dictionary<(int, int), int>();
            var cutPoints = new List<Vector3>();
            var triangles = new List<int>[source.subMeshCount];
            var capSubmesh = 0;
            var capUv = new Vector4[uvs.Length];
            var capColor = Color.white;
            var bestDepth = float.NegativeInfinity;
            var bestSpan = 0f;
            var polygon = new int[4];
            var edgeVertices = new int[2];
            for (var submesh = 0; submesh < triangles.Length; submesh++)
            {
                if (source.GetTopology(submesh) != MeshTopology.Triangles)
                    throw new InvalidOperationException($"{source.name} needs triangle topology for slicing.");
                var input = source.GetTriangles(submesh);
                var output = triangles[submesh] = new List<int>(input.Length);
                for (var i = 0; i < input.Length; i += 3)
                {
                    var p = points[input[i]];
                    if (Vector3.Cross(points[input[i + 1]] - p, points[input[i + 2]] - p).sqrMagnitude <= 1e-14f)
                        continue;
                    var count = 0;
                    var edgeCount = 0;
                    for (var j = 0; j < 3; j++)
                    {
                        var from = input[i + j];
                        var to = input[i + (j + 1) % 3];
                        var fromBelow = points[from].y < cut;
                        if (fromBelow) polygon[count++] = from;
                        if (fromBelow == (points[to].y < cut)) continue;

                        var edge = (Math.Min(from, to), Math.Max(from, to));
                        if (!crossing.TryGetValue(edge, out var index))
                        {
                            var t = (cut - points[from].y) / (points[to].y - points[from].y);
                            var point = Vector3.LerpUnclamped(points[from], points[to], t);
                            point.y = cut;
                            index = positions.Count;
                            crossing.Add(edge, index);
                            positions.Add(point);
                            if (normals.Count > 0) normals.Add(Vector3.LerpUnclamped(normals[from], normals[to], t).normalized);
                            if (tangents.Count > 0)
                            {
                                var tangent = ((Vector3)Vector4.LerpUnclamped(tangents[from], tangents[to], t)).normalized;
                                tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, tangents[from].w));
                            }
                            if (colors.Count > 0) colors.Add(Color.LerpUnclamped(colors[from], colors[to], t));
                            foreach (var uv in uvs)
                                if (uv != null) uv.Add(Vector4.LerpUnclamped(uv[from], uv[to], t));
                        }
                        polygon[count++] = index;
                        edgeVertices[edgeCount++] = index;
                    }

                    for (var corner = 1; corner + 1 < count; corner++)
                    {
                        var a = polygon[0];
                        var b = polygon[corner];
                        var c = polygon[corner + 1];
                        if (Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]).sqrMagnitude <= 1e-14f)
                            continue;
                        output.Add(a);
                        output.Add(b);
                        output.Add(c);
                    }
                    if (edgeCount != 2) continue;
                    var first = positions[edgeVertices[0]];
                    var second = positions[edgeVertices[1]];
                    var span = (second - first).sqrMagnitude;
                    if (span <= weldTolerance * weldTolerance) continue;
                    // weld the cap boundary across UV and hard-normal seams without merging visual vertices.
                    var aCut = cutPoints.FindIndex(point => (point - first).sqrMagnitude <= weldTolerance * weldTolerance);
                    if (aCut < 0) { aCut = cutPoints.Count; cutPoints.Add(first); }
                    var bCut = cutPoints.FindIndex(point => (point - second).sqrMagnitude <= weldTolerance * weldTolerance);
                    if (bCut < 0) { bCut = cutPoints.Count; cutPoints.Add(second); }
                    if (aCut == bCut) continue;
                    var key = (Math.Min(aCut, bCut), Math.Max(aCut, bCut));
                    boundary.TryGetValue(key, out var uses);
                    boundary[key] = uses + 1;

                    // sample the longest edge on the inside face at this height for one flat palette colour.
                    var depth = (first.z + second.z) * 0.5f;
                    if (depth < bestDepth - weldTolerance || (Mathf.Abs(depth - bestDepth) <= weldTolerance && span <= bestSpan))
                        continue;
                    bestDepth = depth;
                    bestSpan = span;
                    capSubmesh = submesh;
                    for (var channel = 0; channel < uvs.Length; channel++)
                        if (uvs[channel] is { } uv)
                            capUv[channel] = (uv[edgeVertices[0]] + uv[edgeVertices[1]]) * 0.5f;
                    if (colors.Count > 0) capColor = Color.Lerp(colors[edgeVertices[0]], colors[edgeVertices[1]], 0.5f);
                }
            }

            var cap = TriangulateCap(cutPoints, boundary, source.name);
            var capStart = positions.Count;
            positions.AddRange(cutPoints);
            foreach (var point in cutPoints)
            {
                if (normals.Count > 0) normals.Add(Vector3.up);
                if (tangents.Count > 0) tangents.Add(new Vector4(1f, 0f, 0f, 1f));
                if (colors.Count > 0) colors.Add(capColor);
                for (var channel = 0; channel < uvs.Length; channel++)
                    if (uvs[channel] != null) uvs[channel].Add(capUv[channel]);
            }
            foreach (var index in cap) triangles[capSubmesh].Add(capStart + index);

            // only write referenced vertices, so the sliced mesh bounds and saved data exclude the removed top.
            var used = new bool[positions.Count];
            foreach (var submesh in triangles)
                foreach (var index in submesh) used[index] = true;
            var remap = new int[positions.Count];
            var kept = 0;
            for (var i = 0; i < used.Length; i++)
            {
                if (!used[i]) continue;
                remap[i] = kept;
                positions[kept] = positions[i];
                if (normals.Count > 0) normals[kept] = normals[i];
                if (tangents.Count > 0) tangents[kept] = tangents[i];
                if (colors.Count > 0) colors[kept] = colors[i];
                foreach (var uv in uvs)
                    if (uv != null) uv[kept] = uv[i];
                kept++;
            }

            var mesh = new Mesh { name = source.name };
            if (kept > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions, 0, kept);
            if (normals.Count > 0) mesh.SetNormals(normals, 0, kept);
            if (tangents.Count > 0) mesh.SetTangents(tangents, 0, kept);
            if (colors.Count > 0) mesh.SetColors(colors, 0, kept);
            for (var channel = 0; channel < uvs.Length; channel++)
            {
                if (uvs[channel] is not { } uv) continue;
                var dimension = source.GetVertexAttributeDimension(VertexAttribute.TexCoord0 + channel);
                if (dimension == 2) mesh.SetUVs(channel, uv.ConvertAll(value => (Vector2)value), 0, kept);
                else if (dimension == 3) mesh.SetUVs(channel, uv.ConvertAll(value => (Vector3)value), 0, kept);
                else mesh.SetUVs(channel, uv, 0, kept);
            }
            mesh.subMeshCount = triangles.Length;
            for (var submesh = 0; submesh < triangles.Length; submesh++)
            {
                var indices = triangles[submesh];
                for (var i = 0; i < indices.Count; i++) indices[i] = remap[indices[i]];
                mesh.SetTriangles(indices, submesh, false);
            }
            if (normals.Count == 0) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static List<int> TriangulateCap(List<Vector3> points, Dictionary<(int, int), int> boundary, string sourceName)
        {
            var neighbours = new List<int>[points.Count];
            var edgeCount = 0;
            foreach (var ((a, b), count) in boundary)
            {
                if (count % 2 == 0) continue;
                (neighbours[a] ??= new List<int>(2)).Add(b);
                (neighbours[b] ??= new List<int>(2)).Add(a);
                edgeCount++;
            }

            var first = Array.FindIndex(neighbours, adjacent => adjacent != null);
            var unsupported = $"{sourceName} needs a single closed cross-section at the cut height.";
            if (edgeCount < 3 || Array.Exists(neighbours, adjacent => adjacent != null && adjacent.Count != 2))
                throw new InvalidOperationException(unsupported);
            var outline = new List<int>(edgeCount) { first };
            var previous = first;
            var current = neighbours[first][0];
            while (current != first && outline.Count < edgeCount)
            {
                outline.Add(current);
                var next = neighbours[current][0] == previous ? neighbours[current][1] : neighbours[current][0];
                previous = current;
                current = next;
            }
            if (current != first || outline.Count != edgeCount) throw new InvalidOperationException(unsupported);

            // the cap faces +Y. XZ winding is reversed when seen from above.
            var area = 0f;
            for (var i = 0; i < outline.Count; i++)
            {
                var a = points[outline[i]];
                var b = points[outline[(i + 1) % outline.Count]];
                area += a.z * b.x - a.x * b.z;
            }
            if (area < 0f) outline.Reverse();

            var triangles = new List<int>((outline.Count - 2) * 3);
            while (outline.Count > 3)
            {
                var clipped = false;
                for (var i = 0; i < outline.Count; i++)
                {
                    var a = outline[(i + outline.Count - 1) % outline.Count];
                    var b = outline[i];
                    var c = outline[(i + 1) % outline.Count];
                    if (Turn(points[a], points[b], points[c]) <= 1e-10f) continue;
                    var occupied = outline.Exists(j => j != a && j != b && j != c
                        && Turn(points[a], points[b], points[j]) >= -1e-10f
                        && Turn(points[b], points[c], points[j]) >= -1e-10f
                        && Turn(points[c], points[a], points[j]) >= -1e-10f);
                    if (occupied) continue;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    outline.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) throw new InvalidOperationException($"Couldn't cap the cut on {sourceName}.");
            }
            triangles.AddRange(outline);
            return triangles;
        }

        private static float Turn(Vector3 a, Vector3 b, Vector3 c) =>
            (b.z - a.z) * (c.x - a.x) - (b.x - a.x) * (c.z - a.z);

        private void ReplaceGenerated(GameObject root, Mesh[] meshes)
        {
            var owner = (Boss3ArenaWallBuilder)target;
            serializedObject.Update();
            var rootProperty = serializedObject.FindProperty("generatedRoot");
            var meshesProperty = serializedObject.FindProperty("generatedMeshes");
            var oldRoot = (GameObject)rootProperty.objectReferenceValue;
            var oldMeshes = new List<Mesh>();
            var ownsOldRoot = oldRoot && oldRoot.transform.parent == owner.transform;
            var retainedColliders = new List<Transform>(2);
            var retainedMeshes = new HashSet<Mesh>();
            if (ownsOldRoot)
            {
                for (var i = 0; i < meshesProperty.arraySize; i++)
                {
                    var mesh = (Mesh)meshesProperty.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (mesh && !EditorUtility.IsPersistent(mesh)) oldMeshes.Add(mesh);
                }

                if (root && oldRoot.transform.localToWorldMatrix.Equals(root.transform.localToWorldMatrix))
                {
                    foreach (var name in new[] { "Wall Collision", "Wall Collision With Entrance" })
                    {
                        var existing = oldRoot.transform.Find(name)?.GetComponent<MeshCollider>();
                        var replacement = root.transform.Find(name)?.GetComponent<MeshCollider>();
                        if (!existing || !replacement || !existing.sharedMesh || !replacement.sharedMesh) continue;
                        var existingMesh = existing.sharedMesh;
                        var replacementMesh = replacement.sharedMesh;
                        if (!existing.transform.localToWorldMatrix.Equals(replacement.transform.localToWorldMatrix)
                            || !existingMesh.vertices.SequenceEqual(replacementMesh.vertices)
                            || !existingMesh.triangles.SequenceEqual(replacementMesh.triangles)) continue;

                        // keep the original collider and mesh references when only the exterior changed.
                        retainedColliders.Add(existing.transform);
                        retainedMeshes.Add(existingMesh);
                        meshes[Array.IndexOf(meshes, replacementMesh)] = existingMesh;
                        DestroyImmediate(replacement.gameObject);
                        DestroyImmediate(replacementMesh);
                    }
                }
            }

            Undo.SetCurrentGroupName(UndoName);
            foreach (var mesh in meshes)
                if (!retainedMeshes.Contains(mesh)) Undo.RegisterCreatedObjectUndo(mesh, UndoName);
            if (root) Undo.RegisterCreatedObjectUndo(root, UndoName);
            foreach (var collider in retainedColliders) Undo.SetTransformParent(collider, root.transform, UndoName);
            if (ownsOldRoot)
            {
                Undo.DestroyObjectImmediate(oldRoot);
                foreach (var mesh in oldMeshes)
                    if (!retainedMeshes.Contains(mesh)) Undo.DestroyObjectImmediate(mesh);
            }
            serializedObject.Update();
            rootProperty.objectReferenceValue = root;
            meshesProperty.arraySize = meshes.Length;
            for (var i = 0; i < meshes.Length; i++)
                meshesProperty.GetArrayElementAtIndex(i).objectReferenceValue = meshes[i];
            serializedObject.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
        }
    }
}
