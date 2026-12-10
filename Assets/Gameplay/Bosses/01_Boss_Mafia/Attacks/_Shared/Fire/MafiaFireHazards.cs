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
            public MafiaFireBoundary Boundary;
            public VolumetricFireVolume Volume;
        }

        internal sealed class Sweep
        {
            internal VolumetricFireSweep Geometry;
            internal float WarningSeconds;
            internal MafiaFireBoundary Boundary;
            internal VolumetricFireVolume Volume;
        }

        private sealed class Throw
        {
            public MafiaMolotovAttack Cast;
            public Vector3 Landing;
            public float StartedAt, Duration;
            public BaseTelegraphEffect Warning;
            public MafiaMolotovVisual Visual;
        }

        private readonly List<Patch> _patches = new();
        private readonly List<Sweep> _sweeps = new(2);
        private readonly List<Throw> _throws = new(4);
        private readonly Dictionary<Player, float> _nextHit = new(4);
        private MafiaFireBoundary _exteriorBoundary, _safeOutline, _scorch;
        private GameManager _flow;
        private Vector4 _scorchCooling;
        private float _scorchOpacity;
        private bool _combatStopped;
        private float _fadeStarted = float.PositiveInfinity;
        private VolumetricFireVolume _exterior;
        private float _spreadAt, _front, _arenaRadius;
        internal Vector4 Arena { get; private set; }
        private MafiaBoss _boss;
        private MafiaFireTuning _tuning;
        private AudioSource _fireLoop;
        // separate from _fireLoop, which is destroyed whenever no molotov pools are burning.
        private AudioSource _ringLoop;
        private float _ringAudioStartedAt, _ringAudioVolume;
        // own source so the release one-shot is not scaled by the ring loop's fade.
        private AudioSource _ringRelease;

        internal void Initialize(MafiaBoss owner, MafiaFireTuning tuning, Vector4 arena)
        {
            _boss = owner;
            _tuning = tuning;
            Arena = arena;
            _arenaRadius = ArenaRadius(transform.position);
            var encounter = FindFirstObjectByType<EncounterManager>();
            if (encounter && encounter.ManagesBoss(owner))
            {
                _flow = encounter.FlowManager;
                _flow.EncounterEnding += OnEncounterEnding;
            }
        }

        private float ArenaRadius(Vector3 centre)
        {
            var x = Mathf.Max(Mathf.Abs(Arena.x - centre.x), Mathf.Abs(Arena.z - centre.x));
            var z = Mathf.Max(Mathf.Abs(Arena.y - centre.z), Mathf.Abs(Arena.w - centre.z));
            return new Vector2(x, z).magnitude;
        }

        private VolumetricFireVolume MakeVolume(VolumetricFireVolume.Shape shape, Vector3 position, float radius,
            float height, float density)
        {
            var volume = Instantiate(_tuning.volumePrefab, position, Quaternion.identity, transform);
            volume.SetShape(shape, radius);
            volume.SetShadingOverride(shape switch
            {
                VolumetricFireVolume.Shape.ClosingRing => _tuning.closingRingShading,
                VolumetricFireVolume.Shape.Sweep => _tuning.sweepShading,
                VolumetricFireVolume.Shape.Pool => _tuning.poolShading,
                VolumetricFireVolume.Shape.Campfire => _tuning.impactShading,
                _ => null,
            });
            volume.SetReadability(height, density);
            volume.Ignite();
            return volume;
        }

        internal Sweep StartSweep(Vector3 centre, float angle, float warning, float duration)
        {
            var geometry = _tuning.CreateSweep(centre, Time.time + warning, angle, duration, ArenaRadius(centre));
            var sweep = new Sweep
            {
                Geometry = geometry,
                WarningSeconds = warning,
                Boundary = new MafiaFireBoundary(_tuning, transform, centre, Arena, 2, geometry.Shape.x),
            };
            sweep.Boundary.PresentSweep(geometry, warning > 0f ? 0f : -1f, Time.time);
            _sweeps.Add(sweep);
            return sweep;
        }

        internal void EndEmission(Sweep sweep)
        {
            if (!_sweeps.Contains(sweep)) return;
            if (Time.time <= sweep.Geometry.StartsAt)
            {
                CancelSweep(sweep);
                return;
            }
            sweep.Geometry = sweep.Geometry.StopEmitting(Time.time);
            if (sweep.Volume) sweep.Volume.SetSweep(sweep.Geometry, _tuning.jetHeight);
        }

        private void CancelSweep(Sweep sweep)
        {
            sweep.Boundary.Remove();
            if (sweep.Volume)
            {
                sweep.Volume.gameObject.SetActive(false);
                Destroy(sweep.Volume.gameObject);
            }
            _sweeps.Remove(sweep);
        }

        private void UpdateSweeps(float now)
        {
            for (var i = _sweeps.Count - 1; i >= 0; i--)
            {
                var sweep = _sweeps[i];
                var geometry = sweep.Geometry;
                if (now >= geometry.EndsAt)
                {
                    CancelSweep(sweep);
                    continue;
                }
                var age = now - geometry.StartsAt;
                if (age >= 0f && !sweep.Volume)
                {
                    sweep.Volume = MakeVolume(VolumetricFireVolume.Shape.Sweep, geometry.Centre,
                        geometry.Shape.x, 1f, _tuning.jetDensityScale);
                    sweep.Volume.SetSweep(geometry, _tuning.jetHeight);
                }

                sweep.Boundary.PresentSweep(geometry,
                    age < 0f ? Mathf.InverseLerp(-sweep.WarningSeconds, 0f, age) : -1f, now);
            }
        }

        internal void StartExterior()
        {
            _spreadAt = Time.time + _tuning.warningSeconds + _tuning.damageGrace;
            _front = _arenaRadius;
            _exteriorBoundary = new MafiaFireBoundary(_tuning, transform, transform.position,
                Arena, 1, _arenaRadius, _tuning.safeRadius);
            _safeOutline = new MafiaFireBoundary(_tuning, transform, transform.position,
                Arena, 0, _tuning.safeRadius);
            _exteriorBoundary.Present(0f);
            _safeOutline.Present(-1f, outlineOnly: true);
            PlayRingRelease();
        }

        // ringAudio's Release Sound plays once when phase two's ring warning appears.
        private void PlayRingRelease()
        {
            var audio = _tuning.ringAudio;
            if (!audio || !audio.releaseSound) return;
            if (!_ringRelease)
            {
                _ringRelease = gameObject.AddComponent<AudioSource>();
                _ringRelease.playOnAwake = false;
                _ringRelease.outputAudioMixerGroup = audio.output;
            }
            _ringRelease.PlayOneShot(audio.releaseSound, audio.volume);
        }

        internal bool LaunchMolotov(MafiaMolotovAttack cast, Vector3 landing)
        {
            if (_combatStopped) return false;
            var start = _boss.transform.position;
            start.y = landing.y + .8f;
            var duration = _tuning.MolotovFlightSeconds;
            var warning = Instantiate(_tuning.molotovWarning, transform);
            warning.Begin(new TelegraphInfo(start, landing, duration)
                { Radius = _tuning.poolRadius });
            var visual = new GameObject("Molotov flight").AddComponent<MafiaMolotovVisual>();
            visual.transform.SetParent(transform, false);
            visual.Initialize(_tuning, start, landing);
            _throws.Add(new Throw
            {
                Cast = cast, Landing = landing, StartedAt = Time.time, Duration = duration,
                Warning = warning, Visual = visual
            });
            return true;
        }

        internal void CancelThrows(MafiaMolotovAttack cast)
        {
            for (var i = _throws.Count - 1; i >= 0; i--)
            {
                var flight = _throws[i];
                if (flight.Cast != cast) continue;
                RemoveWarning(flight);
                if (flight.Visual)
                {
                    flight.Visual.gameObject.SetActive(false);
                    Destroy(flight.Visual.gameObject);
                }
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
                var progress = (Time.time - flight.StartedAt) / flight.Duration;
                if (progress < 1f)
                {
                    if (flight.Visual) flight.Visual.PresentFlight(progress);
                    continue;
                }

                RemoveWarning(flight);
                if (flight.Visual) flight.Visual.Shatter();
                var burst = MakeVolume(VolumetricFireVolume.Shape.Campfire, flight.Landing, _tuning.poolRadius,
                    _tuning.heightScale * 1.45f, _tuning.densityScale);
                burst.IgniteImmediately();
                burst.ExtinguishOver(_tuning.burstSeconds);
                Destroy(burst.gameObject, _tuning.burstSeconds);
                AddPool(flight.Landing);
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
            audio.fireLoop.PlayOn(_fireLoop, 1f, true);
        }

        private void StartRingAudio()
        {
            var audio = _tuning.ringAudio;
            if (!audio) return;
            audio.landing.Play(audio.output);
            if (_ringLoop || audio.fireLoop.IsEmpty) return;
            _ringLoop = gameObject.AddComponent<AudioSource>();
            _ringLoop.outputAudioMixerGroup = audio.output;
            audio.fireLoop.PlayOn(_ringLoop, 1f, true);
            _ringAudioStartedAt = Time.time;
            _ringAudioVolume = _ringLoop.volume;
        }

        // full volume for ringAudioHoldSeconds, then fades out and stops for good.
        private void UpdateRingAudio()
        {
            if (!_ringLoop || !_ringLoop.isPlaying) return;
            var fadeStart = _ringAudioStartedAt + _tuning.ringAudioHoldSeconds;
            if (Time.time < fadeStart) return;
            var fadeSeconds = _tuning.ringAudioFadeSeconds;
            var t = fadeSeconds > 0f ? (Time.time - fadeStart) / fadeSeconds : 1f;
            if (t >= 1f)
            {
                _ringLoop.Stop();
                return;
            }
            // squared curve: loudness drops evenly to the ear instead of hanging on and then cutting out at the end.
            var remaining = 1f - t;
            _ringLoop.volume = _ringAudioVolume * remaining * remaining;
        }

        private void AddPool(Vector3 centre)
        {
            var radius = _tuning.poolRadius;
            var boundary = new MafiaFireBoundary(_tuning, transform, centre, default, 0, radius);
            boundary.Present(-1f);
            _patches.Add(new Patch
            {
                Centre = centre,
                Radius = radius,
                EndsAt = Time.time + _tuning.poolSeconds,
                Boundary = boundary,
                Volume = MakeVolume(VolumetricFireVolume.Shape.Pool, centre, radius * .94f,
                    _tuning.heightScale, _tuning.densityScale)
            });
        }

        private void Update()
        {
            if (_combatStopped)
            {
                var age = Time.unscaledTime - _fadeStarted;
                if (age < 0f) return;
                if (age >= _tuning.scorchFadeSeconds)
                {
                    Shutdown();
                    return;
                }
                var opacity = _scorchOpacity * (1f - Mathf.SmoothStep(0f, 1f, age / _tuning.scorchFadeSeconds));
                _scorch.PresentScorch(_front, _scorchCooling, _tuning.scorchBeyondArena, opacity);
                return;
            }
            if (!_boss || !_boss.isActiveAndEnabled || _boss.IsDefeated || _boss.State == BossState.Inactive)
            {
                Shutdown();
                return;
            }
            UpdateThrows();
            UpdateExterior();
            UpdateRingAudio();
            var now = Time.time;
            UpdateSweeps(now);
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
                if (_exterior && insideArena && InExterior(position))
                {
                    TryDamage(player, null);
                    continue;
                }
                if (insideArena)
                {
                    foreach (var sweep in _sweeps)
                    {
                        if (!sweep.Geometry.Contains(position, now)) continue;
                        TryDamage(player, sweep.Geometry.Centre);
                        break;
                    }
                }
                foreach (var patch in _patches)
                {
                    if (patch.Boundary == null
                        || DistanceSquaredXZ(position, patch.Centre) > patch.Radius * patch.Radius) continue;
                    TryDamage(player, null);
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
            {
                _exterior = MakeVolume(VolumetricFireVolume.Shape.ClosingRing, transform.position,
                    _arenaRadius, 1f, _tuning.ringDensity);
                _exterior.SetGroundClip(Arena);
                _scorch = new MafiaFireBoundary(_tuning, transform, transform.position, Arena,
                    MafiaFireBoundary.ScorchKind, _arenaRadius + _tuning.scorchBeyondArena);
                StartRingAudio();
            }
            var elapsed = Time.time - _spreadAt;
            _front = Mathf.Lerp(_arenaRadius, _tuning.safeRadius, elapsed / _tuning.spreadSeconds);
            var settled = Mathf.InverseLerp(_tuning.spreadSeconds, _tuning.spreadSeconds + _tuning.settleSeconds, elapsed);
            _exterior.SetRing(_front, _tuning.safeRadius, _tuning.ringWidth, _tuning.ringHeight,
                _tuning.exteriorEmbers, settled, _tuning.spreadSeconds, elapsed, _tuning.ringEmission);
            _exteriorBoundary.Present(-1f, _front);
            _scorchCooling = new Vector4(_arenaRadius, _tuning.safeRadius, elapsed / _tuning.spreadSeconds, _tuning.scorchStrength);
            _scorchOpacity = Mathf.SmoothStep(0f, 1f, elapsed / .5f);
            _scorch.PresentScorch(_front, _scorchCooling, _tuning.scorchBeyondArena, _scorchOpacity);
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

        // floor fire (patches and the closing ring) is a hazard with no direction, so no parry can block it.
        // the jet sweep comes from its emitter, so it keeps a direction.
        private void TryDamage(Player player, Vector3? source)
        {
            if (_nextHit.TryGetValue(player, out var next) && Time.time < next) return;
            _nextHit[player] = Time.time + _tuning.damageInterval;
            var incoming = source.HasValue ? source.Value - player.transform.position : Vector3.zero;
            player.Health.TryTakeDamage(_tuning.damage, incoming, _boss);
        }

        private bool ContainsArena(Vector3 point) =>
            point.x >= Arena.x && point.x <= Arena.z && point.z >= Arena.y && point.z <= Arena.w;

        private static float DistanceSquaredXZ(Vector3 a, Vector3 b)
        {
            var delta = a - b;
            return delta.x * delta.x + delta.z * delta.z;
        }

        internal void StopCombat()
        {
            if (_combatStopped) return;
            _combatStopped = true;
            if (_scorch == null || _tuning.scorchFadeSeconds <= 0f)
            {
                Shutdown();
                return;
            }

            if (_fireLoop) _fireLoop.Stop();
            if (_ringLoop) _ringLoop.Stop();
            if (_ringRelease) _ringRelease.Stop();
            foreach (Transform child in transform)
                if (child != _scorch.Transform) child.gameObject.SetActive(false);

            if (!_flow) _fadeStarted = Time.unscaledTime;
        }

        private void OnEncounterEnding(bool victory)
        {
            StopCombat();
            _fadeStarted = Time.unscaledTime;
        }

        internal void Shutdown()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_flow) _flow.EncounterEnding -= OnEncounterEnding;
            _scorch?.Remove();
            foreach (var patch in _patches) patch.Boundary?.Remove();
            foreach (var sweep in _sweeps) sweep.Boundary.Remove();
            _exteriorBoundary?.Remove();
            _safeOutline?.Remove();
        }
    }
}
