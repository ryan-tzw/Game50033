using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ActivationPattern = Game50033.Boss3ClubLightingTuning.ActivationPattern;
using Random = System.Random;

namespace Game50033
{
    // Read the spectrum after the equalizer's LateUpdate has filled it.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class Boss3ClubLighting : MonoBehaviour
    {
        private enum Pattern { Sweep, Cross, Orbit }

        private static readonly int BeamColour = Shader.PropertyToID("_BeamColour");
        private static readonly int BeamSoftness = Shader.PropertyToID("_BeamSoftness");
        private static readonly int BeamNoise = Shader.PropertyToID("_BeamNoise");
        private static readonly int BeamTime = Shader.PropertyToID("_BeamTime");
        private static readonly int BeamFloor = Shader.PropertyToID("_BeamFloor");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light[] spotlights;
        [SerializeField] private Boss3ArenaWallBuilder arena;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private Boss3Controller boss;
        [SerializeField] private Boss3MusicSpectrum spectrum;
        [SerializeField] private Boss3ClubLightingTuning tuning;
        [SerializeField] private Material beamMaterial;
        [SerializeField] private Material[] neonMaterials;

        private sealed class Spotlight
        {
            internal Light Light;
            internal bool OriginallyEnabled;
            internal Quaternion OriginalRotation;
            internal Color OriginalColour;
            internal float OriginalIntensity;
            internal float OriginalRange;
            internal float OriginalOuterAngle;
            internal float OriginalInnerAngle;
            internal Transform Transform;
            internal MeshRenderer Beam;
        }

        private sealed class NeonAccent
        {
            internal Renderer Renderer;
            internal int Slot;
            internal MaterialPropertyBlock Original;
            internal MaterialPropertyBlock Animated;
            internal Color BaseEmission;
        }

        private readonly List<Spotlight> _lights = new(4);
        private readonly List<NeonAccent> _accents = new();
        private readonly Random _random = new();
        private MaterialPropertyBlock _beamProperties;
        private Mesh _cone;
        private Pattern _pattern;
        private Pattern _previousPattern;
        private float _holdRemaining;
        private float _patternBlend;
        private float _phaseBlend;
        private float _showBlend;
        private float _angle;
        private float _hazeTime;
        private float _bass;
        private float _emissionBoost;
        private bool _phaseTwo;
        private bool _showActive;
        private int _activationPatternIndex;
        private int _activationStep;
        private int _paletteOffset;
        private float _activationRemaining;
        private float _switchRemaining;
        private float _recentBass;
        private bool _bassAboveThreshold;
        private bool _primeBeatDetector;
        private bool _beatLightsOn;

        private void OnEnable()
        {
            if (!tuning || !arena || !gameManager || !boss || !spectrum) return;
            _phaseTwo = boss.Phase >= 2;
            boss.PhaseChanged += HandlePhaseChanged;
            _pattern = _previousPattern = Pattern.Sweep;
            _patternBlend = 1f;
            _holdRemaining = NextPatternDuration();
            _phaseBlend = _showBlend = _bass = _emissionBoost = 0f;
            _angle = _hazeTime = 0f;

            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (beamMaterial && layer >= 0)
            {
                _beamProperties ??= new MaterialPropertyBlock();
                _cone = BuildCone();
            }
            if (spotlights != null)
            {
                foreach (var light in spotlights)
                {
                    if (!light || light.type != LightType.Spot || _lights.Exists(state => state.Light == light)) continue;
                    var state = new Spotlight
                    {
                        Light = light,
                        OriginallyEnabled = light.enabled,
                        Transform = light.transform,
                        OriginalRotation = light.transform.rotation,
                        OriginalColour = light.color,
                        OriginalIntensity = light.intensity,
                        OriginalRange = light.range,
                        OriginalOuterAngle = light.spotAngle,
                        OriginalInnerAngle = light.innerSpotAngle
                    };
                    if (_cone)
                    {
                        var beam = new GameObject("Club Haze") { layer = layer };
                        beam.transform.SetParent(state.Transform, false);
                        beam.AddComponent<MeshFilter>().sharedMesh = _cone;
                        state.Beam = beam.AddComponent<MeshRenderer>();
                        state.Beam.sharedMaterial = beamMaterial;
                        state.Beam.shadowCastingMode = ShadowCastingMode.Off;
                        state.Beam.receiveShadows = false;
                        state.Beam.enabled = false;
                    }
                    _lights.Add(state);
                    light.enabled = false;
                }
            }
            BindNeonAccents();
        }

        private void LateUpdate()
        {
            if (_lights.Count == 0) return;
            var delta = Time.unscaledDeltaTime;
            var active = gameManager.State == GameState.Encounter && !boss.IsDefeated;
            var paused = gameManager.IsGamePaused;
            var playing = active && !paused;
            var bass = playing ? ReadBass() : 0f;
            var neonBass = Mathf.Clamp01(bass * tuning.audioSensitivity);
            _bass = Mathf.Lerp(_bass, neonBass,
                1f - Mathf.Exp(-(playing ? tuning.pulseRise : tuning.pulseDecay) * delta));

            var startingShow = active && !_showActive;
            if (startingShow)
            {
                _activationPatternIndex = _activationStep = _paletteOffset = 0;
                _switchRemaining = ActivationStepDelay;
                _activationRemaining = NextDuration(tuning.minimumActivationPatternDuration, tuning.maximumActivationPatternDuration);
                _beatLightsOn = false;
                _primeBeatDetector = true;
            }
            if (!active && _showActive)
                foreach (var state in _lights) RestoreFixture(state);
            _showActive = active;

            if (paused) _primeBeatDetector = true;
            else
            {
                _phaseBlend = AdvanceBlend(_phaseBlend, _phaseTwo ? 1f : 0f, tuning.phaseBlendDuration, delta);
                _showBlend = AdvanceBlend(_showBlend, active ? 1f : 0f, tuning.patternBlendDuration, delta);
                if (active)
                {
                    AdvanceChoreography(delta);
                    AdvanceActivation(delta, bass);
                }
            }

            var show = Mathf.SmoothStep(0f, 1f, _showBlend);
            var phase = Mathf.SmoothStep(0f, 1f, _phaseBlend);
            var pulse = Mathf.Clamp01(_bass * Mathf.Lerp(1f, tuning.phase2PulseMultiplier, phase));
            var centre = arena.transform.position;
            var activation = CurrentActivation;
            for (var i = 0; active && i < _lights.Count; i++)
            {
                var state = _lights[i];
                if (!state.Light) continue;
                var slot = i / (float)_lights.Count;
                var point = Vector3.Lerp(Target(_previousPattern, slot, i), Target(_pattern, slot, i),
                    Mathf.SmoothStep(0f, 1f, _patternBlend)) + centre;
                var aim = Vector3.RotateTowards(Vector3.down, point - state.Transform.position,
                    tuning.maximumTilt * Mathf.Deg2Rad, 0f);
                var rotation = Quaternion.LookRotation(aim, Vector3.forward);
                state.Transform.rotation = Quaternion.Slerp(state.OriginalRotation, rotation, show);

                var switchedOn = state.OriginallyEnabled && (activation switch
                {
                    ActivationPattern.AlternatingPairs => (i & 1) == (_activationStep & 1),
                    ActivationPattern.Chase => i == _activationStep,
                    ActivationPattern.BeatPulse => _beatLightsOn,
                    _ => true
                });
                // Hold the colour while lit so changes in luminance cannot move the floor between bands.
                if (switchedOn && (startingShow || !state.Light.enabled))
                {
                    var palette = _phaseTwo ? tuning.phase2Palette : tuning.phase1Palette;
                    if (palette != null && palette.Length > 0)
                        state.Light.color = palette[(i + _paletteOffset) % palette.Length];
                }
                state.Light.intensity = tuning.activeIntensity;
                state.Light.range = tuning.spotlightRange;
                state.Light.spotAngle = tuning.outerSpotAngle;
                state.Light.innerSpotAngle = tuning.outerSpotAngle * tuning.innerAngleFraction;
                state.Light.enabled = switchedOn;
                PresentBeam(state, centre.y);
            }

            var boost = show * pulse * tuning.neonEmissionStrength;
            if (!Mathf.Approximately(boost, _emissionBoost))
            {
                _emissionBoost = boost;
                foreach (var accent in _accents)
                {
                    if (!accent.Renderer) continue;
                    accent.Animated.SetColor(Emission, accent.BaseEmission * (1f + boost));
                    accent.Renderer.SetPropertyBlock(accent.Animated, accent.Slot);
                }
            }
        }

        private void AdvanceChoreography(float delta)
        {
            _holdRemaining -= delta;
            if (_holdRemaining <= 0f && _patternBlend >= 1f)
            {
                _previousPattern = _pattern;
                _pattern = (Pattern)(((int)_pattern + 1) % 3);
                _patternBlend = 0f;
                _holdRemaining = NextPatternDuration();
            }
            _patternBlend = AdvanceBlend(_patternBlend, 1f, tuning.patternBlendDuration, delta);
            _angle = Mathf.Repeat(_angle + tuning.movementSpeed * Mathf.Lerp(1f, tuning.phase2MovementMultiplier,
                Mathf.SmoothStep(0f, 1f, _phaseBlend)) * Mathf.Deg2Rad * delta, 2f * Mathf.PI);
            _hazeTime += delta;
        }

        private ActivationPattern CurrentActivation => tuning.activationPatterns == null || tuning.activationPatterns.Length == 0
            ? ActivationPattern.Continuous
            : tuning.activationPatterns[_activationPatternIndex % tuning.activationPatterns.Length];

        private float ActivationStepDelay => CurrentActivation is ActivationPattern.AlternatingPairs or ActivationPattern.Chase
            ? Mathf.Max(tuning.activationStepInterval, tuning.minimumSwitchInterval)
            : tuning.minimumSwitchInterval;

        private void AdvanceActivation(float delta, float bass)
        {
            if (_primeBeatDetector)
            {
                _recentBass = bass;
                _bassAboveThreshold = false;
                _primeBeatDetector = false;
            }
            var rise = bass - _recentBass;
            _recentBass = Mathf.Lerp(_recentBass, bass, 1f - Mathf.Exp(-delta / 0.45f));
            var beat = !_bassAboveThreshold && rise >= tuning.beatThreshold;
            if (beat) _bassAboveThreshold = true;
            else if (rise < tuning.beatThreshold * 0.5f) _bassAboveThreshold = false;

            _activationRemaining -= delta;
            _switchRemaining -= delta;
            if (_switchRemaining > 0f) return;

            if (_activationRemaining <= 0f)
            {
                _activationPatternIndex = (_activationPatternIndex + 1) % Mathf.Max(1, tuning.activationPatterns?.Length ?? 0);
                _paletteOffset++;
                _activationStep = 0;
                _beatLightsOn = false;
                _activationRemaining = NextDuration(tuning.minimumActivationPatternDuration, tuning.maximumActivationPatternDuration);
                _switchRemaining = ActivationStepDelay;
                return;
            }
            switch (CurrentActivation)
            {
                case ActivationPattern.AlternatingPairs:
                case ActivationPattern.Chase:
                    var steps = CurrentActivation == ActivationPattern.AlternatingPairs ? 2 : _lights.Count;
                    _activationStep = (_activationStep + 1) % steps;
                    _switchRemaining = ActivationStepDelay;
                    break;
                case ActivationPattern.BeatPulse when _beatLightsOn:
                    _beatLightsOn = false;
                    _switchRemaining = tuning.minimumSwitchInterval;
                    break;
                case ActivationPattern.BeatPulse when !_beatLightsOn && beat:
                    _beatLightsOn = true;
                    _switchRemaining = Mathf.Max(tuning.beatPulseDuration, tuning.minimumSwitchInterval);
                    break;
            }
        }

        private Vector3 Target(Pattern pattern, float slot, int index)
        {
            // Slot order in the scene is left, rear, right, front.
            var bearing = Mathf.PI - slot * (2f * Mathf.PI);
            if (pattern == Pattern.Orbit) bearing += _angle;
            var anchor = new Vector3(Mathf.Cos(bearing) * tuning.orbitRadii.x, 0f,
                Mathf.Sin(bearing) * tuning.orbitRadii.y);
            if (pattern == Pattern.Orbit) return anchor;

            var motion = new Vector3(Mathf.Sin(_angle) * tuning.sweepRange.x, 0f,
                Mathf.Sin(_angle * 2f) * tuning.sweepRange.y);
            if (pattern == Pattern.Cross && (index & 1) != 0)
                motion = -motion;
            return anchor + motion;
        }

        private float ReadBass()
        {
            var levels = spectrum.Levels;
            var count = Mathf.Min(levels.Length, tuning.bassBands);
            if (count <= 0) return 0f;
            var total = 0f;
            for (var i = 0; i < count; i++) total += levels[i];
            return total / count;
        }

        private void PresentBeam(Spotlight state, float floor)
        {
            if (!state.Beam) return;
            var light = state.Light;
            state.Beam.enabled = light.isActiveAndEnabled && light.intensity > 0f && tuning.beamOpacity > 0.001f;
            if (!state.Beam.enabled) return;

            var length = Mathf.Min(light.range, tuning.beamLength);
            var radius = length * Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad);
            state.Beam.transform.localScale = new Vector3(radius, radius, length);
            var colour = light.color;
            colour.a = tuning.beamOpacity;
            _beamProperties.SetColor(BeamColour, colour);
            _beamProperties.SetFloat(BeamSoftness, tuning.beamSoftness);
            _beamProperties.SetFloat(BeamNoise, tuning.noiseStrength);
            _beamProperties.SetFloat(BeamTime, _hazeTime);
            _beamProperties.SetFloat(BeamFloor, floor);
            state.Beam.SetPropertyBlock(_beamProperties);
        }

        private void BindNeonAccents()
        {
            if (neonMaterials == null || neonMaterials.Length == 0) return;
            foreach (var renderer in arena.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    var material = materials[slot];
                    if (!material || Array.IndexOf(neonMaterials, material) < 0 || !material.HasProperty(Emission)) continue;
                    var original = new MaterialPropertyBlock();
                    var animated = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original, slot);
                    renderer.GetPropertyBlock(animated, slot);
                    _accents.Add(new NeonAccent
                    {
                        Renderer = renderer, Slot = slot, Original = original, Animated = animated,
                        BaseEmission = original.HasColor(Emission) ? original.GetColor(Emission) : material.GetColor(Emission)
                    });
                }
            }
        }

        private float NextPatternDuration() => NextDuration(tuning.minimumPatternDuration, tuning.maximumPatternDuration);

        private float NextDuration(float minimum, float maximum)
            => Mathf.Lerp(minimum, Mathf.Max(minimum, maximum), (float)_random.NextDouble());

        private static float AdvanceBlend(float current, float target, float duration, float delta)
            => duration <= 0f ? target : Mathf.MoveTowards(current, target, delta / duration);

        private void HandlePhaseChanged(int phase) => _phaseTwo = phase >= 2;

        private static void RestoreFixture(Spotlight state)
        {
            if (state.Beam) state.Beam.enabled = false;
            if (!state.Light) return;
            state.Transform.rotation = state.OriginalRotation;
            state.Light.color = state.OriginalColour;
            state.Light.intensity = state.OriginalIntensity;
            state.Light.range = state.OriginalRange;
            state.Light.spotAngle = state.OriginalOuterAngle;
            state.Light.innerSpotAngle = state.OriginalInnerAngle;
            state.Light.enabled = state.OriginallyEnabled;
        }

        private void OnDisable()
        {
            if (boss) boss.PhaseChanged -= HandlePhaseChanged;
            foreach (var state in _lights)
            {
                RestoreFixture(state);
                if (state.Beam) Destroy(state.Beam.gameObject);
            }
            foreach (var accent in _accents)
                if (accent.Renderer) accent.Renderer.SetPropertyBlock(accent.Original.isEmpty ? null : accent.Original, accent.Slot);
            if (_cone) Destroy(_cone);
            _cone = null;
            _lights.Clear();
            _accents.Clear();
            _showActive = false;
        }

        private static Mesh BuildCone()
        {
            const int sides = 32;
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            for (var i = 0; i < sides; i++)
            {
                var angle = i * (2f * Mathf.PI / sides);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 1f);
                triangles[3 * i] = 0;
                triangles[3 * i + 1] = (i + 1) % sides + 1;
                triangles[3 * i + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Boss 3 Haze Cone", vertices = vertices, triangles = triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
