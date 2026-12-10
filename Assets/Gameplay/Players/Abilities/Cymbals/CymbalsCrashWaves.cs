namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    // presentation only: the Crash. During the windup it previews the hit cone, filling from the tip.
    // At the slam it plays a clash burst at the cymbals, fast pressure bands that sweep a rounded sector and
    // leave a faint wash, faceted ground spikes leaning toward the far edge with dust where the lead band
    // passes, and sidewash off the cone's flanks.
    // Damage and resonance are resolved once by CymbalsAbilities at the slam; nothing here can hit.
    [DisallowMultipleComponent]
    public sealed class CymbalsCrashWaves : MonoBehaviour
    {
        private enum Shape { Burst, Spike, Dust, Streak, Aftermath }

        private struct Pending
        {
            public Vector3 Position;
            public Vector3 Outward;
            public float Radius;
            public bool Side;
        }

        private struct PendingDust
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float EmitAt;
            public float Size;
            public float Life;
            public Color Color;
        }

        private static readonly int HotColorId = Shader.PropertyToID("_HotColor");
        private static readonly int BodyColorId = Shader.PropertyToID("_BodyColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int ShapeId = Shader.PropertyToID("_Shape");
        private static readonly int ShardsId = Shader.PropertyToID("_Shards");
        private static readonly int FrontsId = Shader.PropertyToID("_Fronts");
        private static readonly int BandAlphaId = Shader.PropertyToID("_BandAlpha");
        private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        private static readonly int WashId = Shader.PropertyToID("_Wash");
        private static readonly int WashAlphaId = Shader.PropertyToID("_WashAlpha");
        private static readonly int EdgeTaperId = Shader.PropertyToID("_EdgeTaper");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");
        private static readonly int HalfSlopeId = Shader.PropertyToID("_HalfSlope");
        private static readonly int BreakupId = Shader.PropertyToID("_Breakup");
        private static readonly int CellId = Shader.PropertyToID("_Cell");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int PreviewId = Shader.PropertyToID("_Preview");
        private static readonly int ChargeId = Shader.PropertyToID("_Charge");
        private static readonly int PreviewFillId = Shader.PropertyToID("_PreviewFill");
        private static readonly int PreviewOutlineId = Shader.PropertyToID("_PreviewOutline");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

        private static readonly List<ParticleSystemVertexStream> BillboardStreams = new()
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent,
            ParticleSystemVertexStream.StableRandomX,
        };

        private static readonly List<ParticleSystemVertexStream> MeshStreams = new()
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent,
            ParticleSystemVertexStream.StableRandomX,
        };

        private const int SpikeSides = 5;
        private const int AftermathBudget = 192;

        [SerializeField] private CymbalsTuning tuning;

        private readonly List<Pending> _pending = new();
        private readonly List<PendingDust> _pendingDust = new(AftermathBudget);
        private readonly ParticleSystem[] _systems = new ParticleSystem[(int)Shape.Aftermath + 1];
        private readonly Material[] _particleMaterials = new Material[(int)Shape.Aftermath + 1];
        private Material _particleSource;
        private Transform _bands;
        private MeshRenderer _bandRenderer;
        private Mesh _bandMesh;
        private Vector2 _bandMeshSize;
        private Mesh _spikeMesh;
        private Vector2 _spikeMeshShape;
        private MaterialPropertyBlock _block;
        private Vector3 _tip;
        private Vector3 _direction = Vector3.forward;
        private float _startedAt = float.NegativeInfinity;
        private float _seed;
        private Vector3 _previewTip;
        private Vector3 _previewDirection = Vector3.forward;
        private float _previewCharge;
        private int _previewFrame = -1;

        private bool Playing => !float.IsNegativeInfinity(_startedAt);

        private void OnEnable()
        {
            if (tuning == null)
            {
                Debug.LogError("CymbalsCrashWaves requires a CymbalsTuning asset.", this);
                enabled = false;
                return;
            }
            // native-backed blocks do not survive a play-mode script reload.
            _block ??= new MaterialPropertyBlock();
        }

        // the hit area during the windup. Call it every windup frame; it hides itself on any frame without a call.
        public void ShowPreview(Vector3 tip, Vector3 direction, float progress)
        {
            if (!isActiveAndEnabled) return;
            Ensure(tuning.crash, tuning.crash.effect);
            _previewTip = tip;
            _previewDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _previewCharge = Mathf.Clamp01(progress);
            _previewFrame = Time.frameCount;
        }

        public void Play(Vector3 tip, Vector3 direction)
        {
            if (!isActiveAndEnabled) return;
            var crash = tuning.crash;
            var effect = crash.effect;
            Ensure(crash, effect);
            _previewFrame = -1;
            _tip = tip;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _startedAt = Time.time;
            _seed = Random.value * 100f;

            Emit(Shape.Burst, tip + Vector3.up * effect.burstHeight, Vector3.zero, effect.burstSize,
                effect.burstTime, Color.white);
            QueueSpikesAndSidewash(crash, effect);
            QueueAftermath(crash, effect);
        }

        private void QueueAftermath(CymbalsTuning.CrashSettings crash, CymbalsTuning.CrashEffectSettings effect)
        {
            if (effect.particleMaterial == null) return;
            var available = AftermathBudget - _systems[(int)Shape.Aftermath].particleCount - _pendingDust.Count;
            var count = Mathf.Min(effect.aftermathPuffs, available);
            if (count <= 0) return;

            var reach = crash.Reach;
            crash.GetFlanks(_tip, _direction, out var left, out var right);
            var leftOut = Vector3.Cross(left - _tip, Vector3.up).normalized;
            var rightOut = Vector3.Cross(Vector3.up, right - _tip).normalized;
            var nearCount = Mathf.RoundToInt(count * 0.17f);
            for (var i = 0; i < count; i++)
            {
                var nearClash = i < nearCount;
                var onLeft = i % 2 == 0;
                var along = nearClash ? Random.Range(0.03f, 0.18f) : Random.Range(0.18f, 0.96f);
                var outline = Vector3.Lerp(_tip, onLeft ? left : right, along);
                var centre = _tip + _direction * (crash.length * along);
                var origin = Vector3.Lerp(centre, outline, nearClash ? Random.value : Random.Range(0.82f, 1f));
                var outward = onLeft ? leftOut : rightOut;
                var kick = effect.aftermathKick + (nearClash ? 0.35f : 0f);
                var color = Color.Lerp(effect.aftermathDark, effect.aftermathLight, Random.value);
                color.a = effect.aftermathOpacity * Random.Range(0.65f, 1f);

                // Invert the lead band's cubic ease-out to schedule dust at each world-space site.
                var radius = Mathf.Clamp01(Vector3.Distance(_tip, origin) / reach);
                var arrival = 1f - Mathf.Pow(1f - radius, 1f / 3f);
                _pendingDust.Add(new PendingDust
                {
                    Position = origin + Vector3.up * (effect.groundOffset + 0.015f),
                    Velocity = (outward - _direction * kick).normalized * effect.aftermathSpeed * Random.Range(0.65f, 1.35f),
                    EmitAt = _startedAt + effect.travelTime * arrival,
                    Size = Random.Range(effect.aftermathSize.x, effect.aftermathSize.y),
                    Life = Random.Range(effect.aftermathLife.x, effect.aftermathLife.y),
                    Color = color,
                });
            }
        }

        private void QueueSpikesAndSidewash(CymbalsTuning.CrashSettings crash, CymbalsTuning.CrashEffectSettings effect)
        {
            _pending.Clear();
            var reach = crash.Reach;
            var side = Vector3.Cross(Vector3.up, _direction);
            var halfSlope = crash.width * 0.5f / crash.length;

            // area-uniform points in the triangle, kept clear of the tip and the very edges.
            for (var i = 0; i < effect.spikeSites; i++)
            {
                var depth = crash.length * Mathf.Sqrt(Mathf.Lerp(effect.spikeStart * effect.spikeStart, 1f, Random.value));
                var lateral = (Random.value * 2f - 1f) * depth * halfSlope * 0.8f;
                var offset = _direction * depth + side * lateral;
                _pending.Add(new Pending { Position = _tip + offset, Radius = offset.magnitude / reach });
            }

            // sidewash starts on both edges, spaced along them.
            crash.GetFlanks(_tip, _direction, out var left, out var right);
            var leftOut = Vector3.Cross(left - _tip, Vector3.up).normalized;
            var rightOut = Vector3.Cross(Vector3.up, right - _tip).normalized;
            for (var i = 0; i < effect.sidewashPerSide; i++)
            {
                var along = Mathf.Lerp(0.3f, 0.95f, (i + Random.value * 0.6f) / Mathf.Max(1, effect.sidewashPerSide));
                AddSide(Vector3.Lerp(_tip, left, along), leftOut);
                AddSide(Vector3.Lerp(_tip, right, along), rightOut);
            }

            void AddSide(Vector3 position, Vector3 outward) =>
                _pending.Add(new Pending
                {
                    Position = position,
                    Outward = outward,
                    Radius = Vector3.Distance(_tip, position) / reach,
                    Side = true,
                });
        }

        private void LateUpdate()
        {
            if (_bands == null) return;
            for (var i = _pendingDust.Count - 1; i >= 0; i--)
            {
                var dust = _pendingDust[i];
                if (Time.time < dust.EmitAt) continue;
                Emit(Shape.Aftermath, dust.Position, dust.Velocity, dust.Size, dust.Life, dust.Color);
                _pendingDust.RemoveAt(i);
            }

            var crash = tuning.crash;
            var effect = crash.effect;
            if (Playing)
            {
                var lastBand = (effect.bandCount - 1) * effect.bandStagger;
                if (Time.time - _startedAt > lastBand + effect.travelTime + effect.decayTime) Stop();
            }

            var previewing = !Playing && _previewFrame == Time.frameCount;
            _bandRenderer.enabled = (Playing || previewing) && effect.bandMaterial != null;
            if (!_bandRenderer.enabled) return;

            // The effect stays where it was placed even if the player moves away.
            var tip = Playing ? _tip : _previewTip;
            var direction = Playing ? _direction : _previewDirection;
            var parentScale = transform.lossyScale;
            _bands.SetPositionAndRotation(tip + Vector3.up * effect.groundOffset, Quaternion.LookRotation(direction, Vector3.up));
            _bands.localScale = new Vector3(1f / Safe(parentScale.x), 1f / Safe(parentScale.y), 1f / Safe(parentScale.z));

            _block.Clear();
            // tuning applies through the block, so edits show on the next frame and the asset is never rewritten.
            _block.SetColor(HotColorId, tuning.palette.hot);
            _block.SetColor(BodyColorId, tuning.palette.body);
            _block.SetColor(RimColorId, tuning.palette.light);
            _block.SetFloat(ReachId, crash.Reach);
            _block.SetFloat(HalfSlopeId, crash.width * 0.5f / crash.length);
            if (previewing)
            {
                _block.SetFloat(PreviewId, 1f);
                _block.SetFloat(ChargeId, _previewCharge);
                _block.SetFloat(PreviewFillId, effect.previewFill);
                _block.SetFloat(PreviewOutlineId, effect.previewOutline);
                _block.SetFloat(OutlineWidthId, effect.previewOutlineWidth);
                _bandRenderer.SetPropertyBlock(_block);
                return;
            }

            var elapsed = Time.time - _startedAt;
            var fronts = Vector4.zero;
            var alphas = Vector4.zero;
            for (var i = 0; i < effect.bandCount && i < 4; i++)
            {
                var t = (elapsed - i * effect.bandStagger) / effect.travelTime;
                if (t < 0f) continue;
                // ease-out: the band leaves the clash fast and settles on the far end as it fades.
                var front = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
                var fade = Mathf.Clamp01((elapsed - i * effect.bandStagger - effect.travelTime) / effect.decayTime);
                fronts[i] = front * (1f + effect.bandThickness * fade);
                alphas[i] = (1f - fade * fade) * (i == 0 ? 1f : 0.8f);
            }
            // the wash shows the hit area briefly, then clears well before the bands finish.
            var washFade = Mathf.Clamp01((elapsed - effect.travelTime) / (effect.decayTime * 0.5f));

            _block.SetFloat(PreviewId, 0f);
            _block.SetVector(FrontsId, fronts);
            _block.SetVector(BandAlphaId, alphas);
            _block.SetFloat(WashAlphaId, 1f - washFade);
            _block.SetFloat(SeedId, _seed);
            _block.SetFloat(ThicknessId, effect.bandThickness);
            _block.SetFloat(WashId, effect.washOpacity);
            _block.SetFloat(EdgeTaperId, effect.bandEdgeTaper);
            _block.SetFloat(BreakupId, effect.breakup);
            _block.SetFloat(CellId, effect.breakupCell);
            _bandRenderer.SetPropertyBlock(_block);

            // spikes, dust and sidewash appear as the lead band reaches them.
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                var pending = _pending[i];
                if (pending.Radius > fronts.x) continue;
                if (pending.Side) EmitSidewash(effect, pending);
                else EmitSpikes(effect, pending);
                _pending.RemoveAt(i);
            }
        }

        private void EmitSpikes(CymbalsTuning.CrashEffectSettings effect, Pending pending)
        {
            // each spike leans toward the far edge: its mesh leans along +Z, so only a turn about Y is needed.
            var yaw = Mathf.Atan2(_direction.x, _direction.z) * Mathf.Rad2Deg;
            var side = Vector3.Cross(Vector3.up, _direction);
            var tallest = 0f;
            for (var i = 0; i < effect.spikesPerSite; i++)
            {
                var height = Random.Range(effect.spikeHeight.x, effect.spikeHeight.y) * (i == 0 ? 1f : 0.7f);
                tallest = Mathf.Max(tallest, height);
                var spread = i == 0 ? Vector3.zero : (side * (Random.value - 0.5f) + _direction * (Random.value - 0.5f)) * height;
                var turn = yaw + Random.Range(-effect.spikeYawJitter, effect.spikeYawJitter);
                Emit(Shape.Spike, pending.Position + spread, Vector3.zero, height, effect.spikeLife, Color.white,
                    new Vector3(0f, turn, 0f));
            }
            for (var i = 0; i < effect.dustPerSite; i++)
            {
                var spread = Random.insideUnitCircle;
                var velocity = new Vector3(spread.x, 0f, spread.y) * effect.dustSpeed + Vector3.up * effect.dustSpeed * 0.6f;
                Emit(Shape.Dust, pending.Position + Vector3.up * tallest * 0.2f, velocity,
                    Random.Range(effect.dustSize.x, effect.dustSize.y),
                    Random.Range(effect.dustLife.x, effect.dustLife.y), tuning.palette.dust);
            }
        }

        private void EmitSidewash(CymbalsTuning.CrashEffectSettings effect, Pending pending)
        {
            var velocity = (pending.Outward - _direction * effect.sidewashKick).normalized * effect.sidewashSpeed;
            Emit(Shape.Streak, pending.Position + Vector3.up * 0.06f, velocity, effect.sidewashSize,
                effect.sidewashLife, Color.white);
        }

        private void Emit(Shape shape, Vector3 position, Vector3 velocity, float size, float life, Color color,
            Vector3? rotation = null)
        {
            var system = _systems[(int)shape];
            if (system == null) return;
            var parameters = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = color,
                applyShapeToPosition = false,
            };
            if (rotation.HasValue) parameters.rotation3D = rotation.Value;
            system.Emit(parameters, 1);
        }

        private void Ensure(CymbalsTuning.CrashSettings crash, CymbalsTuning.CrashEffectSettings effect)
        {
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (layer < 0) layer = 0;

            if (_bands == null)
            {
                var go = new GameObject("Crash bands") { layer = layer };
                go.transform.SetParent(transform, false);
                _bandMesh = new Mesh { name = "Crash bands" };
                go.AddComponent<MeshFilter>().sharedMesh = _bandMesh;
                _bandRenderer = go.AddComponent<MeshRenderer>();
                _bandRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bandRenderer.receiveShadows = false;
                _bandRenderer.enabled = false;
                _bands = go.transform;
            }
            _bandRenderer.sharedMaterial = effect.bandMaterial;
            var size = new Vector2(crash.width, crash.length);
            if (size != _bandMeshSize)
            {
                _bandMeshSize = size;
                _bandMesh.Clear();
                _bandMesh.vertices = crash.LocalFootprint();
                var triangles = new int[CymbalsTuning.CrashSettings.ArcSegments * 3];
                for (var i = 0; i < triangles.Length / 3; i++)
                {
                    triangles[i * 3 + 1] = i + 1;
                    triangles[i * 3 + 2] = i + 2;
                }
                _bandMesh.triangles = triangles;
            }

            if (_particleSource != effect.particleMaterial)
            {
                for (var i = 0; i < _particleMaterials.Length; i++)
                    if (_particleMaterials[i] != null) Destroy(_particleMaterials[i]);
                _particleSource = effect.particleMaterial;
                for (var i = 0; i < _particleMaterials.Length; i++)
                    _particleMaterials[i] = _particleSource != null
                        ? new Material(_particleSource) { name = $"{_particleSource.name} ({(Shape)i})" } : null;
            }
            for (var i = 0; i < _systems.Length; i++)
            {
                var material = _particleMaterials[i];
                if (material != null)
                {
                    material.SetFloat(ShapeId, i);
                    material.SetFloat(ShardsId, effect.burstShards);
                    material.SetColor(HotColorId, tuning.palette.hot);
                    material.SetColor(BodyColorId, tuning.palette.body);
                    material.SetColor(RimColorId, tuning.palette.light);
                    material.SetColor(DeepColorId, tuning.palette.deep);
                }
                if (_systems[i] == null) _systems[i] = CreateSystem((Shape)i, layer);
                if (i == (int)Shape.Aftermath)
                {
                    var limit = _systems[i].limitVelocityOverLifetime;
                    limit.drag = effect.aftermathDrag;
                }
                _systems[i].GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            }
            EnsureSpikeMesh(effect);
        }

        // a faceted cone one unit tall with its foot at the origin, leaning toward +Z by the tuned angle.
        private void EnsureSpikeMesh(CymbalsTuning.CrashEffectSettings effect)
        {
            var shape = new Vector2(effect.spikeWidth, effect.spikeLean);
            if (_spikeMesh != null && shape == _spikeMeshShape) return;
            _spikeMeshShape = shape;
            if (_spikeMesh == null) _spikeMesh = new Mesh { name = "Crash spike" };

            var lean = effect.spikeLean * Mathf.Deg2Rad;
            var apex = new Vector3(0f, Mathf.Cos(lean), Mathf.Sin(lean));
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            // the foot sinks a little below the floor so no gap shows where it meets the ground.
            var foot = Vector3.down * 0.08f;
            for (var i = 0; i < SpikeSides; i++)
            {
                var a = i * Mathf.PI * 2f / SpikeSides;
                var b = (i + 1) * Mathf.PI * 2f / SpikeSides;
                var p0 = foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * effect.spikeWidth;
                var p1 = foot + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * effect.spikeWidth;
                var normal = Vector3.Cross(apex - p0, p1 - p0).normalized;
                if (Vector3.Dot(normal, (p0 + p1) * 0.5f - foot) < 0f) normal = -normal;
                var start = vertices.Count;
                vertices.Add(p0);
                vertices.Add(apex);
                vertices.Add(p1);
                normals.Add(normal);
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                // the particle shader draws both sides, so winding order does not matter.
                triangles.AddRange(new[] { start, start + 1, start + 2 });
            }
            _spikeMesh.Clear();
            _spikeMesh.SetVertices(vertices);
            _spikeMesh.SetNormals(normals);
            _spikeMesh.SetUVs(0, uvs);
            _spikeMesh.SetTriangles(triangles, 0);
            _spikeMesh.RecalculateBounds();
            if (_systems[(int)Shape.Spike] != null)
                _systems[(int)Shape.Spike].GetComponent<ParticleSystemRenderer>().mesh = _spikeMesh;
        }

        private ParticleSystem CreateSystem(Shape shape, int layer)
        {
            var go = new GameObject($"Crash {shape}") { layer = layer };
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = shape == Shape.Aftermath ? AftermathBudget : 64;
            main.gravityModifier = shape == Shape.Dust ? -0.08f : 0f;
            main.startRotation3D = shape == Shape.Spike;
            var emission = system.emission;
            emission.enabled = false;
            var shapeModule = system.shape;
            shapeModule.enabled = false;
            if (shape is Shape.Dust or Shape.Streak or Shape.Aftermath)
            {
                // drag lets dust and sidewash burst out then hang, instead of drifting at a constant speed.
                var limit = system.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = shape == Shape.Dust ? 4f : 7f;
                if (shape == Shape.Aftermath) limit.limit = float.MaxValue;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = false;
            }
            if (shape == Shape.Spike)
            {
                // burst up out of the ground fast, hold, then sink back in.
                var grow = system.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0f, 0f, 9f), new Keyframe(0.14f, 1.1f), new Keyframe(0.24f, 1f),
                    new Keyframe(0.6f, 1f), new Keyframe(1f, 0f)));
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            switch (shape)
            {
                case Shape.Spike:
                    renderer.renderMode = ParticleSystemRenderMode.Mesh;
                    renderer.alignment = ParticleSystemRenderSpace.World;
                    renderer.mesh = _spikeMesh;
                    renderer.SetActiveVertexStreams(MeshStreams);
                    break;
                case Shape.Streak:
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.12f;
                    renderer.lengthScale = 1.5f;
                    renderer.SetActiveVertexStreams(BillboardStreams);
                    break;
                default:
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    renderer.alignment = ParticleSystemRenderSpace.View;
                    renderer.SetActiveVertexStreams(BillboardStreams);
                    break;
            }
            system.Play();
            return system;
        }

        private static float Safe(float value) => Mathf.Abs(value) < 0.0001f ? 1f : value;

        private void Stop()
        {
            _startedAt = float.NegativeInfinity;
            _pending.Clear();
            if (_bandRenderer != null) _bandRenderer.enabled = false;
        }

        private void OnDisable()
        {
            Stop();
            _pendingDust.Clear();
            _previewFrame = -1;
            foreach (var system in _systems)
                if (system != null) system.Clear();
        }

        private void OnDestroy()
        {
            if (_bandMesh != null) Destroy(_bandMesh);
            if (_spikeMesh != null) Destroy(_spikeMesh);
            foreach (var material in _particleMaterials)
                if (material != null) Destroy(material);
        }
    }
}
