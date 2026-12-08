using System.Collections.Generic;
using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaFireHazards : MonoBehaviour
    {
        private sealed class Patch
        {
            public Vector3 Centre;
            public float Radius, EndsAt, ExtinguishedAt;
            public bool ClipToArena;
            public MafiaFireBoundary Boundary;
            public VolumetricFireVolume Volume;
        }

        private sealed class Throw
        {
            public MafiaMolotovAttack Cast;
            public Vector3 Landing, Start;
            public float ReleasesAt;
            public BaseTelegraphEffect Warning;
            public Transform Bottle;
        }

        private readonly List<Patch> _patches = new();
        private readonly List<Throw> _throws = new(4);
        private readonly Dictionary<Player, float> _nextHit = new(4);
        private MafiaFireBoundary _exteriorBoundary, _safeOutline;
        private VolumetricFireVolume _exterior;
        private float _spreadAt, _front, _arenaRadius;
        internal Vector4 Arena { get; private set; }
        private MafiaBoss _boss;
        private MafiaFireTuning _tuning;
        private AudioSource _fireLoop;

        internal void Initialize(MafiaBoss owner, MafiaFireTuning tuning, Vector4 arena)
        {
            _boss = owner;
            _tuning = tuning;
            Arena = arena;
            var x = Mathf.Max(Mathf.Abs(arena.x), Mathf.Abs(arena.z));
            var z = Mathf.Max(Mathf.Abs(arena.y), Mathf.Abs(arena.w));
            _arenaRadius = new Vector2(x, z).magnitude;
        }

        internal VolumetricFireVolume MakeVolume(VolumetricFireVolume.Shape shape, Vector3 position, Quaternion rotation,
            float radius, float length = 6f)
        {
            var volume = Instantiate(_tuning.volumePrefab, position, rotation, transform);
            volume.SetShape(shape, radius, length);
            var density = shape switch
            {
                VolumetricFireVolume.Shape.Exterior => _tuning.exteriorDensityScale,
                VolumetricFireVolume.Shape.Jet => _tuning.jetDensityScale,
                _ => _tuning.densityScale
            };
            if (shape is VolumetricFireVolume.Shape.Exterior or VolumetricFireVolume.Shape.Jet)
                volume.SetGroundClip(Arena);
            volume.SetReadability(_tuning.heightScale, density);
            volume.Ignite();
            return volume;
        }

        internal void StartExterior()
        {
            _spreadAt = Time.time + _tuning.warningSeconds;
            _front = _arenaRadius;
            _exteriorBoundary = new MafiaFireBoundary(_tuning, transform, transform.position, Quaternion.identity,
                Arena, 1, _arenaRadius, _tuning.safeRadius);
            _safeOutline = new MafiaFireBoundary(_tuning, transform, transform.position, Quaternion.identity,
                Arena, 0, _tuning.safeRadius);
            _exteriorBoundary.Present(0f);
            _safeOutline.Present(-1f, outlineOnly: true);
        }

        internal void QueueMolotov(MafiaMolotovAttack cast, Vector3 landing, float windup)
        {
            var warning = Instantiate(_tuning.molotovWarning, transform);
            warning.Begin(new TelegraphInfo(_boss.transform.position, landing, windup + _tuning.flightSeconds)
                { Radius = _tuning.poolRadius });
            _throws.Add(new Throw { Cast = cast, Landing = landing, ReleasesAt = Time.time + windup, Warning = warning });
        }

        internal void CancelPendingThrows(MafiaMolotovAttack cast)
        {
            for (var i = _throws.Count - 1; i >= 0; i--)
            {
                var flight = _throws[i];
                if (flight.Cast != cast || flight.Bottle) continue;
                RemoveWarning(flight);
                _throws.RemoveAt(i);
            }
        }

        private static void RemoveWarning(Throw flight)
        {
            if (!flight.Warning) return;
            flight.Warning.gameObject.SetActive(false);
            Destroy(flight.Warning.gameObject);
        }

        private void UpdateThrows()
        {
            for (var i = _throws.Count - 1; i >= 0; i--)
            {
                var flight = _throws[i];
                if (Time.time < flight.ReleasesAt) continue;
                if (!flight.Bottle)
                {
                    if (flight.Cast) flight.Cast.PresentThrow();
                    flight.Start = _boss.transform.position + Vector3.up * .8f;
                    var bottle = new GameObject("Molotov bottle") { layer = LayerMask.NameToLayer("SpriteVisual") };
                    bottle.transform.SetParent(transform, false);
                    var sprite = bottle.AddComponent<SpriteRenderer>();
                    sprite.sprite = _tuning.bottle;
                    sprite.sharedMaterial = _tuning.bottleMaterial;
                    sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    flight.Bottle = bottle.transform;
                }
                var t = Mathf.Clamp01((Time.time - flight.ReleasesAt) / _tuning.flightSeconds);
                var position = Vector3.Lerp(flight.Start, flight.Landing, t) + Vector3.up * (4f * _tuning.flightApex * t * (1f - t));
                var camera = Camera.main;
                var facing = camera ? camera.transform.rotation : Quaternion.identity;
                flight.Bottle.SetPositionAndRotation(position, facing * Quaternion.AngleAxis(t * 540f, Vector3.forward));
                if (t < 1f) continue;

                RemoveWarning(flight);
                Destroy(flight.Bottle.gameObject);
                var burst = MakeVolume(VolumetricFireVolume.Shape.Campfire, flight.Landing, Quaternion.identity, _tuning.poolRadius);
                burst.SetReadability(_tuning.heightScale * 1.45f, _tuning.densityScale);
                burst.IgniteImmediately();
                burst.ExtinguishOver(_tuning.burstSeconds);
                Destroy(burst.gameObject, _tuning.burstSeconds);
                AddPatch(flight.Landing, _tuning.poolRadius, _tuning.poolSeconds, trail: false);
                StartPoolAudio();
                _throws.RemoveAt(i);
            }
        }

        private void StartPoolAudio()
        {
            var audio = _tuning.poolAudio;
            if (!audio) return;
            audio.landing.Play(audio.output);
            if (_fireLoop || audio.fireLoop.IsEmpty) return;
            _fireLoop = gameObject.AddComponent<AudioSource>();
            _fireLoop.outputAudioMixerGroup = audio.output;
            audio.fireLoop.PlayOn(_fireLoop, 0f, true);
        }

        internal void AddPatch(Vector3 centre, float radius, float seconds, bool trail)
        {
            if (trail)
            {
                foreach (var existing in _patches)
                    if (existing.Boundary != null && (existing.Centre - centre).sqrMagnitude < radius * radius * .8f)
                        return;
            }
            if (trail && !ContainsArena(centre)) return;
            var clip = trail ? Arena : default;
            var boundary = new MafiaFireBoundary(_tuning, transform, centre, Quaternion.identity, clip, 0, radius);
            boundary.Present(-1f);
            var volume = MakeVolume(VolumetricFireVolume.Shape.Pool, centre, Quaternion.identity, radius * .94f);
            volume.SetGroundClip(clip);
            _patches.Add(new Patch
            {
                Centre = centre,
                Radius = radius,
                ClipToArena = trail,
                EndsAt = Time.time + seconds,
                Boundary = boundary,
                Volume = volume
            });
        }

        private void Update()
        {
            if (!_boss || !_boss.isActiveAndEnabled || _boss.IsDefeated || _boss.State == BossState.Inactive)
            {
                Shutdown();
                return;
            }
            UpdateThrows();
            UpdateExterior();
            var hasActivePools = false;
            for (var i = _patches.Count - 1; i >= 0; i--)
            {
                var patch = _patches[i];
                if (patch.Boundary != null && Time.time >= patch.EndsAt)
                {
                    patch.Boundary.Remove();
                    patch.Boundary = null;
                    patch.Volume.ExtinguishOver(_tuning.poolFadeSeconds);
                    patch.ExtinguishedAt = Time.time + _tuning.poolFadeSeconds;
                }
                if (patch.Boundary != null) hasActivePools = true;
                else if (Time.time >= patch.ExtinguishedAt)
                {
                    Destroy(patch.Volume.gameObject);
                    _patches.RemoveAt(i);
                }
            }
            if (_fireLoop && !hasActivePools)
            {
                _fireLoop.Stop();
                Destroy(_fireLoop);
                _fireLoop = null;
            }
            foreach (var player in _boss.Targets)
            {
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                var position = player.transform.position;
                var insideArena = ContainsArena(position);
                if (_exterior && insideArena && Time.time >= _spreadAt + _tuning.damageGrace && InExterior(position))
                {
                    TryDamage(player, transform.position);
                    continue;
                }
                foreach (var patch in _patches)
                {
                    if (patch.Boundary == null || patch.ClipToArena && !insideArena
                        || DistanceSquaredXZ(position, patch.Centre) > patch.Radius * patch.Radius) continue;
                    TryDamage(player, patch.Centre);
                    break;
                }
            }
        }

        private void UpdateExterior()
        {
            if (_exteriorBoundary == null) return;
            if (Time.time < _spreadAt)
            {
                _exteriorBoundary.Present(1f - Mathf.Clamp01((_spreadAt - Time.time) / _tuning.warningSeconds));
                return;
            }
            if (!_exterior)
                _exterior = MakeVolume(VolumetricFireVolume.Shape.Exterior, transform.position, Quaternion.identity, _arenaRadius);
            _front = Mathf.Lerp(_arenaRadius, _tuning.safeRadius,
                Mathf.SmoothStep(0f, 1f, (Time.time - _spreadAt) / _tuning.spreadSeconds));
            _exterior.SetShape(VolumetricFireVolume.Shape.Exterior, _arenaRadius, safeRadius: _front);
            _exteriorBoundary.Present(-1f, _front);
            if (_safeOutline != null && _front <= _tuning.safeRadius)
            {
                _safeOutline.Remove();
                _safeOutline = null;
            }
        }

        private bool InExterior(Vector3 position)
        {
            var distance = DistanceSquaredXZ(position, transform.position);
            return distance >= _front * _front && distance <= _arenaRadius * _arenaRadius;
        }

        internal void TryDamage(Player player, Vector3 source)
        {
            if (_nextHit.TryGetValue(player, out var next) && Time.time < next) return;
            _nextHit[player] = Time.time + _tuning.damageInterval;
            player.Health.TryTakeDamage(_tuning.damage, source - player.transform.position, _boss);
        }

        internal void Fade(VolumetricFireVolume volume)
        {
            if (!volume) return;
            volume.ExtinguishOver(_tuning.jetFadeSeconds);
            Destroy(volume.gameObject, _tuning.jetFadeSeconds);
        }

        internal bool ContainsArena(Vector3 point) =>
            point.x >= Arena.x && point.x <= Arena.z && point.z >= Arena.y && point.z <= Arena.w;

        private static float DistanceSquaredXZ(Vector3 a, Vector3 b)
        {
            var delta = a - b;
            return delta.x * delta.x + delta.z * delta.z;
        }

        internal void Shutdown()
        {
            foreach (var patch in _patches) patch.Boundary?.Remove();
            _exteriorBoundary?.Remove();
            _safeOutline?.Remove();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
