using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using MeshUpdateFlags = UnityEngine.Rendering.MeshUpdateFlags;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace Game50033
{
    internal sealed class MafiaSpiralProjectiles : MonoBehaviour
    {
        private sealed class Shot
        {
            public Vector3 Position, Direction;
            public double UpdatedAt;
            public float Remaining, Speed;
            public int Contacts, Damage;
        }

        private sealed class Impact
        {
            public Vector3 Position;
            public float EndedAt;
        }

        private struct Target
        {
            public Player Player;
            public Vector3 Centre;
            public float Radius;
        }

        private readonly List<Shot> _shots = new(256);
        private readonly List<Impact> _impacts = new(64);
        private readonly List<Target> _targets = new(4);
        private readonly ObjectPool<Shot> _shotPool = new(() => new Shot(), defaultCapacity: 256);
        private readonly ObjectPool<Impact> _impactPool = new(() => new Impact(), defaultCapacity: 64);

        private MafiaSpiralTuning _tuning;
        private MafiaBoss _boss;
        private GameManager _flow;
        private Camera _camera;
        private bool _ended;
        private float _halfLength, _radius, _halfShaft;
        private Vector2 _bulletScale;
        private Vector4 _bulletUv;
        private Vector4[] _impactUvs;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Vector3[] _vertices;
        private Vector2[] _uvs;
        private int[] _indices;
        private Bounds _bounds;

        internal float TravelDistance => Mathf.Max(.1f, _tuning.projectileSpeed) * _tuning.projectileLifetime;

        internal void Initialize(MafiaBoss boss, MafiaSpiralTuning tuning)
        {
            _boss = boss;
            _tuning = tuning;
            _halfLength = Mathf.Max(.025f, tuning.projectileLength * .5f);
            _radius = Mathf.Clamp(tuning.projectileWidth * .5f, .005f, _halfLength);
            _halfShaft = _halfLength - _radius;
            _camera = Camera.main;
            // the original round bullet occupies the middle eight pixels of its frame
            _bulletScale = tuning.bullet.rect.size * new Vector2(_halfLength, _radius) / 8f;
            _bulletUv = AtlasRect(tuning.bullet);
            var frames = tuning.impactFrames;
            _impactUvs = new Vector4[frames.Length];
            for (var i = 0; i < frames.Length; i++) _impactUvs[i] = AtlasRect(frames[i]);

            gameObject.layer = LayerMask.NameToLayer("PixelWorldVFX");
            var arena = boss.GetArenaBounds();
            var y = boss.FireGroundY + tuning.projectileHeight;
            var spritePadding = Mathf.Max(_bulletScale.magnitude, tuning.impactSize);
            var extension = (TravelDistance + spritePadding) * 2f;
            _bounds = new Bounds(new Vector3((arena.x + arena.z) * .5f, y, (arena.y + arena.w) * .5f),
                new Vector3(arena.z - arena.x + extension, spritePadding * 2f, arena.w - arena.y + extension));
            _mesh = new Mesh { name = "Batched spiral bullet and impact sprites" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.enabled = false;
            _renderer.sharedMaterial = tuning.tracerMaterial;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_SpiralSpriteMode", 1f);
            properties.SetTexture("_SpiralAtlas", tuning.bullet.texture);
            _renderer.SetPropertyBlock(properties);
            ReserveQuadCapacity(256);

            var encounter = FindFirstObjectByType<EncounterManager>();
            if (encounter && encounter.ManagesBoss(boss))
            {
                _flow = encounter.FlowManager;
                _flow.EncounterEnding += OnEncounterEnding;
                _flow.EncounterReset += OnEncounterReset;
            }
        }

        private static Vector4 AtlasRect(Sprite sprite)
        {
            var rect = sprite.rect;
            return new Vector4(rect.xMin / sprite.texture.width, rect.yMin / sprite.texture.height,
                rect.xMax / sprite.texture.width, rect.yMax / sprite.texture.height);
        }

        internal void Launch(Vector3 origin, Vector3 direction, double emittedAt, int damage)
        {
            if (_ended) return;
            var shot = _shotPool.Get();
            shot.Position = origin;
            shot.Direction = direction;
            shot.UpdatedAt = emittedAt;
            shot.Remaining = TravelDistance;
            shot.Speed = Mathf.Max(.1f, _tuning.projectileSpeed);
            shot.Damage = damage;
            shot.Contacts = 0;
            _shots.Add(shot);
        }

        private void LateUpdate()
        {
            if (_ended || !_boss || Time.deltaTime <= 0f) return;
            var now = Time.timeAsDouble;
            if (_shots.Count != 0)
            {
                ReadTargets();
                for (var i = _shots.Count - 1; i >= 0; i--)
                {
                    var shot = _shots[i];
                    var distance = Mathf.Min(shot.Remaining, (float)(now - shot.UpdatedAt) * shot.Speed);
                    if (distance < 0f) continue;
                    if (TryHit(shot, distance, out var contact))
                    {
                        ReturnShot(i, shot);
                        PlayImpact(contact);
                        continue;
                    }

                    shot.Remaining -= distance;
                    if (shot.Remaining <= 0f)
                    {
                        ReturnShot(i, shot);
                        continue;
                    }
                    shot.Position += shot.Direction * distance;
                    shot.UpdatedAt = now;
                }
            }

            for (var i = _impacts.Count - 1; i >= 0; i--)
            {
                var impact = _impacts[i];
                if (Time.time < impact.EndedAt) continue;
                _impactPool.Release(impact);
                _impacts.RemoveAt(i);
            }
            Present();
        }

        private void ReadTargets()
        {
            _targets.Clear();
            foreach (var player in _boss.Targets)
            {
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                player.Hurtbox.GetWorldCapsule(out var bottom, out var top, out var radius);
                // avatar hurtboxes are upright. cache their centre line once for the barrage.
                var y = _boss.FireGroundY + _tuning.projectileHeight;
                var nearest = Mathf.Clamp(y, Mathf.Min(bottom.y, top.y), Mathf.Max(bottom.y, top.y));
                var height = y - nearest;
                var reach = radius + _radius;
                if (Mathf.Abs(height) >= reach) continue;
                var centre = (bottom + top) * .5f;
                centre.y = y;
                _targets.Add(new Target { Player = player, Centre = centre, Radius = Mathf.Sqrt(reach * reach - height * height) });
            }
        }

        private bool TryHit(Shot shot, float step, out Vector3 contact)
        {
            // a parry shield met before any body stops the bullet there.
            var tip = shot.Position + shot.Direction * _halfShaft;
            var parried = ParryShield.TryFindFirst(_boss.Targets, tip, tip + shot.Direction * step, _radius,
                out var parrier, out var parryFraction, out var parryPoint);
            var reachable = parried ? parryFraction * step : step;
            while (true)
            {
                Player first = null;
                var firstEntry = float.PositiveInfinity;
                var firstCentre = Vector3.zero;
                for (var i = 0; i < _targets.Count; i++)
                {
                    var target = _targets[i];
                    if ((shot.Contacts & (1 << target.Player.PlayerIndex)) != 0) continue;
                    var offset = target.Centre - shot.Position;
                    var along = Vector3.Dot(offset, shot.Direction);
                    var besideSquared = Mathf.Max(0f, offset.sqrMagnitude - along * along);
                    var reachSquared = target.Radius * target.Radius;
                    if (besideSquared > reachSquared) continue;
                    var chord = Mathf.Sqrt(reachSquared - besideSquared);
                    var entry = Mathf.Max(0f, along - chord - _halfShaft);
                    if (along + chord < -_halfShaft || entry > reachable || entry >= firstEntry) continue;
                    first = target.Player;
                    firstEntry = entry;
                    firstCentre = target.Centre;
                }

                if (!first) break;
                shot.Contacts |= 1 << first.PlayerIndex;
                if (!first.Health.TryTakeDamage(shot.Damage, -shot.Direction, _boss)) continue;
                var alongCentre = Vector3.Dot(firstCentre - shot.Position, shot.Direction);
                var shaft = shot.Position + shot.Direction * Mathf.Clamp(alongCentre, firstEntry - _halfShaft, firstEntry + _halfShaft);
                contact = Vector3.MoveTowards(shaft, firstCentre, _radius);
                return true;
            }
            if (parried)
            {
                parrier.Abilities.ParryAt(parryPoint);
                contact = parryPoint;
                return true;
            }
            contact = default;
            return false;
        }

        private void ReturnShot(int index, Shot shot)
        {
            _shotPool.Release(shot);
            var last = _shots.Count - 1;
            _shots[index] = _shots[last];
            _shots.RemoveAt(last);
        }

        private void PlayImpact(Vector3 contact)
        {
            if (_impactUvs.Length == 0) return;
            var impact = _impactPool.Get();
            impact.Position = contact;
            impact.EndedAt = Time.time + _tuning.impactDuration;
            _impacts.Add(impact);
        }

        private void Present()
        {
            var count = _shots.Count + _impacts.Count;
            _renderer.enabled = count != 0;
            if (count == 0) return;
            if (!_camera) _camera = Camera.main;
            if (!_camera) return;
            if (count * 4 > _vertices.Length) ReserveQuadCapacity(Mathf.NextPowerOfTwo(count));

            var cameraTransform = _camera.transform;
            var normal = cameraTransform.forward;
            var index = 0;
            foreach (var shot in _shots)
            {
                var along = Vector3.ProjectOnPlane(shot.Direction, normal);
                var across = Vector3.Cross(normal, along).normalized;
                SetQuad(index++, shot.Position, along * _bulletScale.x, across * _bulletScale.y, _bulletUv);
            }
            var extent = _tuning.impactSize * .5f;
            var right = cameraTransform.right * extent;
            var up = cameraTransform.up * extent;
            foreach (var impact in _impacts)
            {
                var elapsed = 1f - (impact.EndedAt - Time.time) / _tuning.impactDuration;
                var frame = Mathf.Clamp((int)(elapsed * _impactUvs.Length), 0, _impactUvs.Length - 1);
                SetQuad(index++, impact.Position, right, up, _impactUvs[frame]);
            }

            _mesh.SetVertices(_vertices, 0, count * 4, MeshUpdateFlags.DontRecalculateBounds);
            _mesh.SetUVs(0, _uvs, 0, count * 4, MeshUpdateFlags.DontRecalculateBounds);
            _mesh.SetIndices(_indices, 0, count * 6, MeshTopology.Triangles, 0, false);
            _mesh.bounds = _bounds;
        }

        private void SetQuad(int index, Vector3 centre, Vector3 along, Vector3 across, Vector4 uv)
        {
            var vertex = index * 4;
            _vertices[vertex] = centre - along - across;
            _vertices[vertex + 1] = centre - along + across;
            _vertices[vertex + 2] = centre + along - across;
            _vertices[vertex + 3] = centre + along + across;
            _uvs[vertex] = new Vector2(uv.x, uv.y);
            _uvs[vertex + 1] = new Vector2(uv.x, uv.w);
            _uvs[vertex + 2] = new Vector2(uv.z, uv.y);
            _uvs[vertex + 3] = new Vector2(uv.z, uv.w);
        }

        private void ReserveQuadCapacity(int capacity)
        {
            _vertices = new Vector3[capacity * 4];
            _uvs = new Vector2[_vertices.Length];
            _indices = new int[capacity * 6];
            for (var i = 0; i < capacity; i++)
            {
                var v = i * 4;
                var t = i * 6;
                _indices[t] = v;
                _indices[t + 1] = v + 1;
                _indices[t + 2] = v + 2;
                _indices[t + 3] = v + 2;
                _indices[t + 4] = v + 1;
                _indices[t + 5] = v + 3;
            }
        }

        private void OnEncounterEnding(bool victory)
        {
            _ended = true;
            Clear();
        }

        private void OnEncounterReset()
        {
            Clear();
            _ended = false;
        }

        internal void Clear()
        {
            foreach (var shot in _shots) _shotPool.Release(shot);
            foreach (var impact in _impacts) _impactPool.Release(impact);
            _shots.Clear();
            _impacts.Clear();
            _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (!_flow) return;
            _flow.EncounterEnding -= OnEncounterEnding;
            _flow.EncounterReset -= OnEncounterReset;
        }
    }
}
