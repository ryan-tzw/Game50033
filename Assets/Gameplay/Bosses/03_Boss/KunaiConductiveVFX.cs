namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class KunaiConductiveVFX : MonoBehaviour
    {
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int JaggednessId = Shader.PropertyToID("_Jaggedness");
        private static readonly int DistortionId = Shader.PropertyToID("_Distortion");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private const float GroundLift = 0.08f;

        private struct Discharge
        {
            public LineRenderer Line;
            public Vector3 Start;
            public Vector3 End;
            public Vector3 Bend;
            public float Born;
            public float Lifetime;
        }

        private readonly Discharge[] _sparks = new Discharge[4];
        private Discharge _groundArc;
        private Discharge _bladeArc;
        private Vector3 _bladeSpan;
        private Vector3 _bladeAcross;
        private Vector3 _bladeFront;
        private int _nextSparkSlot;
        private Boss3Tuning _tuning;
        private MaterialPropertyBlock _properties;
        private System.Random _random;
        private MeshRenderer _glow;
        private Mesh _glowMesh;
        private float _phase;
        private float _nextSpark;
        private float _nextGroundArc;
        private float _nextBladeArc;
        private float _surgeUntil;
        private bool _conducting;

        internal void Build(Material material, Boss3Tuning tuning)
        {
            _tuning = tuning;
            _properties = new MaterialPropertyBlock();
            _random = new System.Random(GetInstanceID());
            _phase = Range(0f, 100f);

            BuildGroundGlow(material);

            for (var i = 0; i < _sparks.Length; i++)
                _sparks[i].Line = CreateLine("Kunai Spark", material, 2);
            _groundArc.Line = CreateLine("Kunai Ground Arc", material, 4);
            _bladeArc.Line = CreateLine("Kunai Blade Arc", material, 4);
        }

        internal void ResetField(SpriteRenderer blade)
        {
            var camera = Camera.main;
            var right = camera ? camera.transform.right : Vector3.right;
            var up = camera ? camera.transform.up : Vector3.up;
            // the embedded sprite is camera-facing with its pivot at the tip of Kunai01.
            var scale = blade.transform.lossyScale;
            _bladeSpan = right * ((blade.flipX ? 0.16f : -0.16f) * Mathf.Abs(scale.x)) + up * (0.38f * Mathf.Abs(scale.y));
            _bladeAcross = right * Vector3.Dot(_bladeSpan, up) - up * Vector3.Dot(_bladeSpan, right);
            _bladeAcross.Normalize();
            _bladeFront = camera ? -camera.transform.forward * 0.14f : Vector3.zero;

            _conducting = false;
            _surgeUntil = 0f;
            _nextSpark = Time.time + Range(0.08f, 0.70f);
            _nextGroundArc = Time.time + Range(0.14f, 0.90f);
            _nextBladeArc = Time.time + Range(0.10f, 0.72f);
            _glow.enabled = false;
            _groundArc.Lifetime = _bladeArc.Lifetime = 0f;
            _groundArc.Line.enabled = _bladeArc.Line.enabled = false;
            for (var i = 0; i < _sparks.Length; i++)
            {
                _sparks[i].Lifetime = 0f;
                _sparks[i].Line.enabled = false;
            }
        }

        internal void SetConducting(bool conducting)
        {
            if (_conducting == conducting) return;
            _conducting = conducting;
            _surgeUntil = 0f;
            if (!conducting) return;
            _nextSpark = Time.time;
            _nextGroundArc = _nextBladeArc = Time.time;
        }

        internal void Surge()
        {
            if (!_conducting || _tuning.kunaiSurgeDuration <= 0f || _tuning.kunaiSurgeStrength <= 0f) return;
            var now = Time.time;
            if (now >= _surgeUntil)
            {
                _nextSpark = now;
                _nextGroundArc = _nextBladeArc = now;
            }
            _surgeUntil = now + _tuning.kunaiSurgeDuration;
        }

        private void Update()
        {
            var now = Time.time;
            var surge = now < _surgeUntil && _tuning.kunaiSurgeDuration > 0f
                ? _tuning.kunaiSurgeStrength * ((_surgeUntil - now) / _tuning.kunaiSurgeDuration)
                : 0f;
            var intensity = 1f + surge;
            var brightness = _conducting ? 1f : _tuning.kunaiUntetheredBrightness;
            var fluctuation = Mathf.PerlinNoise(_phase, now * (_conducting ? 1.9f : 0.8f));
            var glowStrength = _tuning.kunaiGroundGlowOpacity * brightness * Mathf.Lerp(0.78f, 1f, fluctuation) * intensity;
            var tint = _tuning.kunaiGroundGlowTint;
            if (!_conducting)
                tint = Color.Lerp(tint, Color.white * tint.grayscale, 0.28f);
            _properties.Clear();
            _properties.SetFloat(JaggednessId, 0f);
            _properties.SetFloat(DistortionId, 0f);
            _properties.SetFloat(GlowIntensityId, 0f);
            _properties.SetColor(CoreColorId, tint);
            _properties.SetFloat(FadeId, Mathf.Clamp01(glowStrength));
            _glow.SetPropertyBlock(_properties);
            _glow.enabled = glowStrength > 0f;

            var tip = transform.position;
            var rate = (_conducting ? 1f : _tuning.kunaiUntetheredRate) * intensity;
            var size = _conducting ? 1f : 0.55f;
            var reach = _tuning.kunaiDischargeReach;
            if (_tuning.kunaiSparkRate * rate > 0f && now >= _nextSpark)
            {
                ref var spark = ref _sparks[_nextSparkSlot++ % _sparks.Length];
                spark.Born = now;
                spark.Lifetime = Range(0.12f, 0.23f);
                spark.Start = tip + Vector3.up * Range(0.09f, 0.30f);
                spark.End = spark.Start + Direction() * (reach * size * Range(0.7f, 1.35f)) + Vector3.up * Range(0.07f, 0.30f);
                _nextSpark = now + Range(0.58f, 1.45f) / (_tuning.kunaiSparkRate * rate);
            }

            if (_tuning.kunaiArcRate * rate > 0f && now >= _nextGroundArc)
            {
                var direction = Direction();
                var floorPoint = tip + Vector3.up * (GroundLift + 0.02f);
                _groundArc.Born = now;
                _groundArc.Lifetime = Range(0.10f, 0.22f);
                _groundArc.Start = floorPoint;
                _groundArc.End = floorPoint + direction * (reach * size * Range(0.37f, 0.96f));
                _groundArc.Bend = Vector3.Cross(Vector3.up, direction) * (reach * size * Range(0.08f, 0.21f));
                _nextGroundArc = now + Range(0.56f, 1.45f) / (_tuning.kunaiArcRate * rate);
            }

            if (_tuning.kunaiBladeArcRate * rate > 0f && now >= _nextBladeArc)
            {
                var bladeOrigin = tip + _bladeFront;
                _bladeArc.Born = now;
                _bladeArc.Lifetime = Range(0.15f, 0.27f);
                _bladeArc.Start = bladeOrigin + _bladeSpan * Range(0.02f, 0.16f);
                _bladeArc.End = bladeOrigin + _bladeSpan * Range(0.83f, 1.10f);
                var bend = Range(0.055f, 0.12f) * (_conducting ? 1f : 0.70f);
                _bladeArc.Bend = _bladeAcross * (Range(0f, 1f) < 0.5f ? bend : -bend);
                _nextBladeArc = now + Range(0.65f, 1.40f) / (_tuning.kunaiBladeArcRate * rate);
            }

            foreach (var spark in _sparks)
            {
                if (!Present(spark, now, brightness, intensity, _conducting ? 0.19f : 0.11f)) continue;
                var progress = Mathf.Clamp01((now - spark.Born) / spark.Lifetime);
                var front = 1f - (1f - progress) * (1f - progress);
                spark.Line.SetPosition(0, Vector3.Lerp(spark.Start, spark.End, Mathf.Max(0f, front - 0.38f)));
                spark.Line.SetPosition(1, Vector3.Lerp(spark.Start, spark.End, Mathf.Max(0.09f, front)));
            }

            PresentArc(_groundArc, now, brightness, intensity, _conducting ? 0.20f : 0.12f);
            PresentArc(_bladeArc, now, brightness, intensity, _conducting ? 0.22f : 0.12f);
        }

        private void PresentArc(Discharge arc, float now, float brightness, float intensity, float width)
        {
            if (!Present(arc, now, brightness, intensity, width)) return;

            var progress = Mathf.Clamp01((now - arc.Born) / arc.Lifetime);
            arc.Line.SetPosition(0, Vector3.Lerp(arc.Start, arc.End, progress * 0.60f));
            arc.Line.SetPosition(1, Vector3.Lerp(arc.Start, arc.End, Mathf.Lerp(0.16f, 0.76f, progress)) + arc.Bend);
            arc.Line.SetPosition(2, Vector3.Lerp(arc.Start, arc.End, Mathf.Lerp(0.32f, 0.92f, progress)) - arc.Bend);
            arc.Line.SetPosition(3, Vector3.Lerp(arc.Start, arc.End, Mathf.Lerp(0.48f, 1f, progress)));
        }

        private bool Present(Discharge discharge, float now, float brightness, float intensity, float width)
        {
            var age = now - discharge.Born;
            discharge.Line.enabled = brightness > 0f && age < discharge.Lifetime;
            if (!discharge.Line.enabled) return false;
            _properties.Clear();
            _properties.SetFloat(FadeId, (1f - age / discharge.Lifetime) * Mathf.Sqrt(brightness));
            _properties.SetFloat(GlowIntensityId, intensity * (_conducting ? 1.8f : 0.8f));
            discharge.Line.widthMultiplier = width;
            discharge.Line.SetPropertyBlock(_properties);
            return true;
        }

        private void BuildGroundGlow(Material material)
        {
            const int sides = 20;
            const int steps = 5;
            var vertices = new Vector3[1 + sides * steps];
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var indices = new int[sides * (3 + (steps - 1) * 6)];
            vertices[0] = Vector3.up * GroundLift;
            uv[0] = new Vector2(0.5f, 0.5f);
            colors[0] = Color.white;
            var rotation = Quaternion.AngleAxis(Range(0f, 360f), Vector3.up);
            var index = 0;
            for (var step = 1; step <= steps; step++)
            {
                var progress = step / (float)steps;
                var alpha = (1f - progress) * (1f - progress);
                var ringStart = 1 + (step - 1) * sides;
                for (var side = 0; side < sides; side++)
                {
                    var angle = side * (2f * Mathf.PI / sides);
                    var reach = _tuning.kunaiGroundGlowReach * (1f + 0.21f * Mathf.Sin(angle * 3f + 0.5f));
                    var radial = rotation * new Vector3(Mathf.Sin(angle) * 0.52f, 0f, Mathf.Cos(angle));
                    var direction = radial * (reach * progress);
                    var current = ringStart + side;
                    var next = ringStart + (side + 1) % sides;
                    vertices[current] = vertices[0] + direction;
                    // sample the lightning core uniformly. vertex alpha supplies the ground falloff.
                    uv[current] = uv[0];
                    colors[current] = new Color(1f, 1f, 1f, alpha);
                    if (step == 1)
                    {
                        indices[index++] = 0;
                        indices[index++] = current;
                        indices[index++] = next;
                    }
                    else
                    {
                        indices[index++] = current - sides;
                        indices[index++] = current;
                        indices[index++] = next;
                        indices[index++] = current - sides;
                        indices[index++] = next;
                        indices[index++] = next - sides;
                    }
                }
            }

            var effect = new GameObject("Kunai Tip Glow") { layer = gameObject.layer };
            effect.transform.SetParent(transform, false);
            _glowMesh = new Mesh
            {
                name = "Kunai Tip Glow",
                vertices = vertices,
                uv = uv,
                colors = colors,
                triangles = indices
            };
            effect.AddComponent<MeshFilter>().sharedMesh = _glowMesh;
            _glow = effect.AddComponent<MeshRenderer>();
            _glow.sharedMaterial = material;
            _glow.shadowCastingMode = ShadowCastingMode.Off;
            _glow.receiveShadows = false;
        }

        private LineRenderer CreateLine(string name, Material material, int points)
        {
            var lineObject = new GameObject(name) { layer = gameObject.layer };
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = points;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private Vector3 Direction() => Quaternion.AngleAxis(Range(0f, 360f), Vector3.up) * Vector3.forward;
        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void OnDestroy()
        {
            if (_glowMesh) Destroy(_glowMesh);
        }
    }
}
