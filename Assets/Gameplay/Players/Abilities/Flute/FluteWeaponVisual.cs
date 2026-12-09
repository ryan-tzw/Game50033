namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;

    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FluteAbilities), typeof(FluteFlow))]
    public sealed class FluteWeaponVisual : FloatingWeaponVisual
    {
        [SerializeField] private FluteTuning tuning;

        private Player _player;
        private FluteAbilities _abilities;
        private FluteFlow _flow;
        [SerializeField] private Transform _root;
        [SerializeField] private Transform _weapon;
        [SerializeField] private SpriteRenderer _tube;
        [SerializeField] private TrailRenderer _trail;
        [SerializeField] private Transform abilityCue;
        [SerializeField] private Transform flowNotes;
        private const int OrbSegments = 24;
        private Mesh _orbMesh;
        private MeshRenderer _orb;
        private TrailRenderer _orbRibbon;
        private SpriteRenderer _orbNote;
        private readonly Color[] _orbColors = new Color[2 * OrbSegments + 1];
        private LineRenderer _evasionRing;
        private FluteAbilities.Action _previousAction;
        private float _displayedFlow;
        private float _displayedCharge;
        private float _releaseStrength;
        private bool _placed;
        private MelodyNote[] _notes;
        private int _driftingNoteCount;
        private int _noteSequence;
        private float _noteRate;
        private float _noteEmission;
        private LineRenderer _melodyRibbon;
        private MelodyNote[] _evasionEchoes;
        private int _echoesEmitted;
        private int _projectileVisualIndex;
        private float _upgradeStartedAt = float.NegativeInfinity;
        private float _scatterReadyAt;

        private struct MelodyNote
        {
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public Vector3 Drift;
            public Quaternion Rotation;
            public float BornAt;
            public float Lifetime;
            public float Phase;
            public float Size;
            public bool Gold;
        }

        private void Awake()
        {
            _player = GetComponent<Player>();
            _abilities = GetComponent<FluteAbilities>();
            _flow = GetComponent<FluteFlow>();
            if (tuning == null || tuning.visuals.material == null || tuning.visuals.weaponMaterial == null
                || tuning.visuals.noteMaterial == null
                || _root == null || _weapon == null
                || _tube == null || _tube.sprite == null || _trail == null || abilityCue == null || flowNotes == null)
            {
                Debug.LogError("FluteWeaponVisual requires Flute tuning and its authored weapon, trail, cue and note references.", this);
                enabled = false;
                return;
            }
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            var settings = tuning.visuals;

            // The prefab owns the artwork and renderer; tuning only sizes and animates it.
            var bounds = _tube.sprite.bounds.size;
            _tube.transform.localScale = new Vector3(settings.weaponSize.x / Mathf.Max(0.001f, bounds.x),
                settings.weaponSize.y / Mathf.Max(0.001f, bounds.y), 1f);

            _trail.time = settings.trailDuration;
            _trail.startWidth = 0.045f;
            _trail.endWidth = 0f;
            _trail.startColor = settings.color;
            _trail.endColor = new Color(settings.color.r, settings.color.g, settings.color.b, 0f);
            _trail.minVertexDistance = 0.02f;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.emitting = false;

            BuildChargeOrb();
            _evasionRing = CreateLine(abilityCue, "Evasive state", settings.material, 0.045f);

            WarmMelody();
            // Follow the authored render layer; layer names can differ from the renderer masks.
            foreach (var renderer in _root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = _tube.gameObject.layer;
            }
            _root.gameObject.SetActive(false);
        }

        private void BuildChargeOrb()
        {
            var orbObject = new GameObject("Special charge orb");
            orbObject.transform.SetParent(abilityCue, false);
            orbObject.AddComponent<MeshFilter>().sharedMesh = _orbMesh = new Mesh { name = "Flute charge orb" };
            _orbMesh.MarkDynamic();
            var points = new Vector3[_orbColors.Length];
            var triangles = new int[9 * OrbSegments];
            for (var index = 0; index < OrbSegments; index++)
            {
                var angle = index * Mathf.PI * 2f / OrbSegments;
                var rim = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var inner = 1 + index;
                var next = 1 + (index + 1) % OrbSegments;
                points[inner] = rim * 0.67f;
                points[inner + OrbSegments] = rim;
                var t = index * 9;
                triangles[t] = 0;
                triangles[t + 1] = next;
                triangles[t + 2] = inner;
                triangles[t + 3] = inner;
                triangles[t + 4] = next;
                triangles[t + 5] = inner + OrbSegments;
                triangles[t + 6] = next;
                triangles[t + 7] = next + OrbSegments;
                triangles[t + 8] = inner + OrbSegments;
            }
            _orbMesh.vertices = points;
            _orbMesh.triangles = triangles;
            _orb = orbObject.AddComponent<MeshRenderer>();
            _orb.sharedMaterial = tuning.visuals.material;
            _orb.shadowCastingMode = ShadowCastingMode.Off;
            _orb.receiveShadows = false;
            _orb.enabled = false;

            var ribbon = new GameObject("Charge orb ribbon");
            ribbon.transform.SetParent(abilityCue, false);
            _orbRibbon = ribbon.AddComponent<TrailRenderer>();
            _orbRibbon.sharedMaterial = tuning.visuals.material;
            _orbRibbon.minVertexDistance = 0.025f;
            _orbRibbon.endWidth = 0f;
            _orbRibbon.numCornerVertices = 2;
            _orbRibbon.shadowCastingMode = ShadowCastingMode.Off;
            _orbRibbon.receiveShadows = false;
            _orbRibbon.emitting = false;
            _orbRibbon.enabled = false;

            if (tuning.melody.noteSprite != null)
                _orbNote = CreateNoteRenderer("Charge orb note");
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += HandleSceneChanged;
        }

        private void WarmMelody()
        {
            if (tuning.melody.noteSprite == null)
            {
                return;
            }

            // Reserve part of one fixed budget for charging; never allocate notes during play.
            var count = Mathf.Clamp(tuning.melody.maximumNotes, 8, 24);
            var chargeCount = Mathf.Clamp(tuning.melody.chargeNotes, 2, Mathf.Min(8, count / 2));
            _driftingNoteCount = count - chargeCount;
            _notes = new MelodyNote[count];
            for (var index = 0; index < count; index++)
            {
                _notes[index].Renderer = CreateNoteRenderer("Melody note");
            }

            _melodyRibbon = CreateLine(flowNotes, "High Flow melody", tuning.visuals.material, 0.012f);
            _melodyRibbon.positionCount = 25;
            _melodyRibbon.enabled = false;

            _evasionEchoes = new MelodyNote[2];
            for (var index = 0; index < _evasionEchoes.Length; index++)

            {
                var echo = CreateNoteRenderer("Evasive flute echo");
                echo.sprite = _tube.sprite;
                _evasionEchoes[index].Renderer = echo;
            }
        }

        private SpriteRenderer CreateNoteRenderer(string objectName)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(flowNotes, false);
            // Keep notes in the same visible front pass as the weapon.
            child.layer = LayerMask.NameToLayer("WeaponVisual");
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = tuning.melody.noteSprite;
            renderer.sharedMaterial = tuning.visuals.noteMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            return renderer;
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            // var visible = _player.isActiveAndEnabled && _player.HasActiveInput
            // && !_player.Health.IsDowned && _abilities.isActiveAndEnabled && _flow.isActiveAndEnabled;
            var visible = CanShowCarriedWeapon(_player)
                && !_player.Health.IsDowned && _abilities.isActiveAndEnabled && _flow.isActiveAndEnabled;
            _root.gameObject.SetActive(visible);

            if (!visible)
            {
                Cancel();
                ClearMelody();
                _placed = false;
                return;
            }

            var camera = Camera.main;

            if (camera == null)
            {
                return;
            }
            if (!_player.Hitstop.IsStopped)
            {
                var blend = 1f - Mathf.Exp(-tuning.visuals.followSharpness * _player.Hitstop.ActionDeltaTime);
                var action = _abilities.CurrentAction;
                if (action == FluteAbilities.Action.Evasive && _previousAction != action)
                {
                    _echoesEmitted = 0;
                    PlayAccent(transform.position + Vector3.up * 0.15f, _abilities.ActionDirection);
                }
                if (action == FluteAbilities.Action.Secondary && _previousAction != action)
                {
                    ScatterNotes(2, false);
                }
                _previousAction = action;
                _displayedFlow = Mathf.Lerp(_displayedFlow, _flow.Normalized, blend);
                PlaceWeapon(camera, blend);
                UpdateChargeOrb(camera, blend);
                DrawEvasionCue();
            }

            // Let detached notes drift on world time while the weapon holds its hitstop pose.
            UpdateMelody(camera);
        }

        private void PlaceWeapon(Camera camera, float blend)
        {
            var settings = tuning.visuals;
            var action = _abilities.CurrentAction;
            var direction = action == FluteAbilities.Action.None ? _player.AimDirection : _abilities.ActionDirection;
            var screenDirection = new Vector2(Vector3.Dot(direction, camera.transform.right),
                Vector3.Dot(direction, camera.transform.up));
            var side = screenDirection.x < -0.001f ? -1f : 1f;
            var angle = Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg - 12f * side;
            var now = _player.Hitstop.ActionTime;
            var wave = Mathf.Sin(now * settings.swayFrequency * Mathf.PI * 2f);
            var position = transform.position + Vector3.up * settings.weaponOffset.y
                + camera.transform.right * (settings.weaponOffset.x * side) + direction * settings.weaponOffset.z;
            position += camera.transform.up * (wave * settings.sway * (1f + _flow.Normalized * 0.5f));
            var progress = _abilities.ActionProgress;
            var gesture = tuning.melody.gestureCurve.Evaluate(progress);
            var emphasis = 1f;

            switch (action)
            {
                case FluteAbilities.Action.Primary:
                    angle += settings.primaryGestureAngle * gesture * side;
                    position -= direction * (settings.primaryRecoil * gesture);
                    break;
                case FluteAbilities.Action.Secondary:
                    angle -= 30f * gesture * side;
                    position -= direction * (0.075f * gesture);
                    break;
                case FluteAbilities.Action.Charge:
                    angle += (20f + _abilities.ChargeNormalized * 35f) * side;
                    position += Vector3.up * (settings.chargeLift * _abilities.ChargeNormalized);
                    emphasis += _abilities.ChargeNormalized * 0.12f;
                    if (_abilities.ChargeNormalized >= 1f)
                    {
                        emphasis += 0.025f * Mathf.Sin(now * 28f);
                    }
                    break;
                case FluteAbilities.Action.Release:
                    angle -= (20f + _releaseStrength * 30f) * gesture * side;
                    position -= direction * (settings.releaseRecoil * (0.4f + _releaseStrength * 0.6f) * gesture);
                    break;
                case FluteAbilities.Action.Evasive:
                    var glide = Mathf.Sin(Mathf.SmoothStep(0f, 1f, progress) * Mathf.PI);
                    angle -= 70f * glide * side;
                    position += camera.transform.right * (glide * 0.08f * side);
                    break;
            }

            var rotation = camera.transform.rotation * Quaternion.AngleAxis(angle, Vector3.forward);
            _weapon.position = _placed ? Vector3.Lerp(_weapon.position, position, blend) : position;
            _weapon.rotation = _placed ? Quaternion.Slerp(_weapon.rotation, rotation, blend) : rotation;
            _weapon.localScale = Vector3.one * emphasis;
            _placed = true;
            var restingTint = Color.Lerp(Color.white, settings.color, _displayedFlow * 0.25f);
            _tube.color = _abilities.ChargeResonating ? Color.Lerp(restingTint, settings.fullChargeColor, 0.8f)
                : restingTint;
            var ribbonColor = settings.color;
            ribbonColor.a = Mathf.Lerp(0.3f, 0.85f, _displayedFlow);
            _trail.startColor = ribbonColor;
            _trail.endColor = new Color(ribbonColor.r, ribbonColor.g, ribbonColor.b, 0f);
            _trail.emitting = _abilities.IsEvasive || action == FluteAbilities.Action.Primary
                || action == FluteAbilities.Action.Secondary
                || action == FluteAbilities.Action.Release;
        }

        private void UpdateChargeOrb(Camera camera, float blend)
        {
            if (!_abilities.IsCharging)
            {
                if (_orb.enabled) ClearChargeOrb();
                return;
            }

            var settings = tuning.visuals;
            var time = _player.Hitstop.ActionTime;
            var charge = _abilities.ChargeNormalized;
            _displayedCharge = Mathf.Lerp(_displayedCharge, charge, blend);
            var position = _abilities.ChargePosition;
            var radius = Mathf.Lerp(settings.orbMinimumRadius, settings.orbMaximumRadius, _displayedCharge);
            if (charge >= 1f)
                radius *= 1f + Mathf.Sin(time * settings.orbPulseFrequency * 2f * Mathf.PI) * settings.orbPulseAmount;
            var flash = Mathf.Clamp01(1f - (time - _upgradeStartedAt) / settings.orbUpgradeFlashDuration);
            radius *= 1f + flash * 0.22f;
            var color = _abilities.ChargeResonating ? settings.fullChargeColor : settings.color;
            _orb.transform.SetPositionAndRotation(position, camera.transform.rotation);
            _orb.transform.localScale = Vector3.one * radius;
            _orbColors[0] = Color.Lerp(color, Color.white, 0.5f + 0.5f * flash);
            var rim = Color.Lerp(color, _orbColors[0], flash);
            rim.a = 0.8f;
            var edge = new Color(color.r, color.g, color.b, 0f);
            for (var index = 0; index < OrbSegments; index++)
            {
                _orbColors[index + 1] = rim;
                _orbColors[index + 1 + OrbSegments] = edge;
            }
            _orbMesh.colors = _orbColors;
            _orb.enabled = true;

            _orbRibbon.transform.position = position;
            _orbRibbon.time = settings.orbRibbonDuration;
            _orbRibbon.startWidth = settings.orbRibbonWidth * Mathf.Lerp(0.5f, 1f, _displayedCharge);
            _orbRibbon.startColor = color;
            _orbRibbon.endColor = edge;
            _orbRibbon.enabled = true;
            _orbRibbon.emitting = true;
            if (_orbNote != null)
            {
                _orbNote.transform.SetPositionAndRotation(position - camera.transform.forward * 0.015f,
                    camera.transform.rotation * Quaternion.AngleAxis(Mathf.Sin(time * 3f) * 10f, Vector3.forward));
                _orbNote.transform.localScale = Vector3.one * (radius * 1.15f / _orbNote.sprite.bounds.size.y);
                _orbNote.color = _abilities.ChargeResonating
                    ? new Color(0.25f, 0.15f, 0.07f) : new Color(0.09f, 0.16f, 0.18f);
                _orbNote.enabled = true;
            }
        }

        private void DrawEvasionCue()
        {
            var settings = tuning.visuals;
            var evasionCenter = transform.position + Vector3.up * 0.055f;
            var ground = Quaternion.Euler(90f, 0f, 0f);
            _evasionRing.enabled = _abilities.IsEvasive && _player.Health.AbilityInvulnerabilityRemaining > 0f;
            if (_evasionRing.enabled)
            {
                var progress = 1f - Mathf.Clamp01(_player.Health.AbilityInvulnerabilityRemaining
                    / Mathf.Max(0.01f, tuning.defensive.invulnerabilityDuration));
                var evadeColor = _abilities.EvasionSucceeded ? settings.fullChargeColor : settings.color;
                evadeColor.a = Mathf.Lerp(1f, 0.55f, progress);
                DrawArc(_evasionRing, evasionCenter, ground, Mathf.Lerp(0.25f, 0.7f, progress), 1f, evadeColor);
            }
        }

        private void UpdateMelody(Camera camera)
        {
            if (_notes == null)
            {
                return;
            }

            var settings = tuning.melody;
            var targetRate = _flow.IsGainingFromMovement
                ? Mathf.Lerp(settings.lowFlowRate, settings.highFlowRate, _displayedFlow) : 0f;
            var blend = 1f - Mathf.Exp(-settings.emissionSmoothing * Time.deltaTime);
            _noteRate = Mathf.Lerp(_noteRate, targetRate, blend);
            _noteEmission = Mathf.Min(2f, _noteEmission + _noteRate * Time.deltaTime);
            while (_noteEmission >= 1f)
            {
                SpawnNote(false, false);
                _noteEmission -= 1f;
            }

            if (_flow.TurnedAbruptly && Time.time >= _scatterReadyAt)
            {
                ScatterNotes(settings.scatterCount, false);
                _scatterReadyAt = Time.time + settings.noteLifetime * 0.25f;
            }

            for (var index = 0; index < _driftingNoteCount; index++)
            {
                ref var note = ref _notes[index];
                if (!note.Renderer.enabled)
                {
                    continue;
                }
                var progress = (Time.time - note.BornAt) / note.Lifetime;
                if (progress >= 1f)
                {
                    note.Renderer.enabled = false;
                    continue;
                }

                var envelope = Mathf.Sin(progress * Mathf.PI);
                var angle = note.Phase + progress * 2.8f;
                var energy = Mathf.Lerp(0.7f, 1f, _displayedFlow);
                var curl = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle))
                    * (settings.curlRadius * envelope * energy);
                var bob = camera.transform.up * (Mathf.Sin(angle * 2f) * 0.025f * envelope * energy);
                var position = note.Origin + note.Drift * Mathf.SmoothStep(0f, 1f, progress)
                    + Vector3.up * (settings.riseDistance * progress) + curl + bob;
                var tilt = Mathf.Sin(angle) * 14f;
                note.Renderer.transform.SetPositionAndRotation(position,
                    camera.transform.rotation * Quaternion.AngleAxis(tilt, Vector3.forward));
                var color = note.Gold ? tuning.visuals.fullChargeColor : tuning.visuals.color;
                var shimmer = note.Gold ? 0.85f + 0.15f * Mathf.Sin(Time.time * 12f + note.Phase) : 1f;
                color.a = Mathf.Min(1f, progress / 0.12f) * (1f - progress) * (1f - progress)
                    * Mathf.Lerp(0.35f, 0.85f, _displayedFlow) * shimmer;
                note.Renderer.color = color;
                note.Renderer.transform.localScale = Vector3.one * (note.Size * (0.9f + envelope * 0.1f));
            }

            UpdateChargeNotes(camera);
            UpdateMelodyRibbon();
            UpdateEvasionEchoes();
        }

        private void SpawnNote(bool scatter, bool gold)
        {
            for (var index = 0; index < _driftingNoteCount; index++)
            {
                ref var note = ref _notes[index];
                if (note.Renderer.enabled)
                {
                    continue;
                }

                var sequence = _noteSequence++;
                var phase = sequence * 2.39996f;
                var direction = _player.Movement.FacingDirection;
                note.Origin = transform.position - direction * 0.12f + Vector3.up * 0.15f;
                note.Drift = -direction * tuning.melody.driftDistance;
                if (scatter)
                {
                    note.Drift += new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase)) * tuning.melody.driftDistance;
                }
                note.BornAt = Time.time;
                note.Lifetime = tuning.melody.noteLifetime * (0.9f + sequence % 3 * 0.1f);
                note.Phase = phase;
                note.Gold = gold || (_displayedFlow >= tuning.melody.goldThreshold && sequence % 4 == 0);
                note.Size = tuning.melody.noteSize / Mathf.Max(0.001f, note.Renderer.sprite.bounds.size.y);
                note.Renderer.enabled = true;
                note.Renderer.color = Color.clear;
                return;
            }
        }

        private void ScatterNotes(int count, bool gold)
        {
            if (_notes == null)
            {
                return;
            }
            for (var index = 0; index < Mathf.Min(count, 4); index++)
            {
                SpawnNote(true, gold);
            }
        }

        private void UpdateChargeNotes(Camera camera)
        {
            var charge = _displayedCharge;
            var color = _abilities.ChargeResonating ? tuning.visuals.fullChargeColor : tuning.visuals.color;
            var time = _player.Hitstop.ActionTime;
            var count = _notes.Length - _driftingNoteCount;
            for (var index = 0; index < count; index++)
            {
                var renderer = _notes[_driftingNoteCount + index].Renderer;
                renderer.enabled = _orb.enabled;
                if (!renderer.enabled) continue;

                var fraction = (float)index / count;
                var inward = Mathf.Repeat(time * 0.9f + fraction, 1f);
                var angle = time * 4f + fraction * Mathf.PI * 2f + inward * 1.6f;
                var radius = Mathf.Lerp(tuning.melody.spiralRadius + 0.24f,
                    tuning.visuals.orbMaximumRadius * 0.65f, inward);
                var offset = camera.transform.right * (Mathf.Cos(angle) * radius)
                    + camera.transform.up * (Mathf.Sin(angle) * radius * 0.72f);
                renderer.transform.SetPositionAndRotation(_abilities.ChargePosition + offset,
                    camera.transform.rotation * Quaternion.AngleAxis(Mathf.Sin(angle) * 20f, Vector3.forward));
                renderer.transform.localScale = Vector3.one * (tuning.melody.noteSize
                    / Mathf.Max(0.001f, renderer.sprite.bounds.size.y));
                color.a = Mathf.Sin(inward * Mathf.PI) * Mathf.Lerp(0.55f, 0.85f, charge);
                renderer.color = color;
            }
        }

        private void UpdateMelodyRibbon()
        {
            var strength = Mathf.InverseLerp(tuning.melody.goldThreshold, 1f, _displayedFlow)
                * Mathf.Clamp01(_noteRate / Mathf.Max(0.01f, tuning.melody.highFlowRate));
            _melodyRibbon.enabled = strength > 0.01f;
            if (!_melodyRibbon.enabled)
            {
                return;
            }
            var color = tuning.visuals.color;
            color.a = strength * 0.12f;
            _melodyRibbon.startColor = Color.clear;
            _melodyRibbon.endColor = color;
            for (var index = 0; index < 25; index++)
            {
                var fraction = index / 24f;
                var angle = Time.time * 1.4f + fraction * Mathf.PI * 2f;
                var radius = tuning.melody.spiralRadius * (0.8f + fraction * 0.2f);
                _melodyRibbon.SetPosition(index, transform.position
                    + new Vector3(Mathf.Cos(angle) * radius, 0.1f + fraction * 0.15f, Mathf.Sin(angle) * radius));
            }
        }

        private void UpdateEvasionEchoes()
        {
            if (_abilities.IsEvasive && !_player.Hitstop.IsStopped && _echoesEmitted < _evasionEchoes.Length
                && _abilities.ActionProgress >= _echoesEmitted * 0.25f)
            {
                ref var echo = ref _evasionEchoes[_echoesEmitted++];
                echo.BornAt = Time.time;
                echo.Origin = _tube.transform.position;
                echo.Rotation = _tube.transform.rotation;
                echo.Renderer.enabled = true;
                echo.Renderer.transform.localScale = _tube.transform.lossyScale;
            }
            for (var index = 0; index < _evasionEchoes.Length; index++)
            {
                ref var echo = ref _evasionEchoes[index];
                if (!echo.Renderer.enabled)
                {
                    continue;
                }
                var progress = Mathf.Clamp01((Time.time - echo.BornAt) / 0.22f);
                var color = _abilities.EvasionSucceeded ? tuning.visuals.fullChargeColor : tuning.visuals.color;
                color.a = tuning.visuals.evasionEchoOpacity * (1f - progress);
                // Hold the captured pose in world space while the player glides onward.
                echo.Renderer.transform.SetPositionAndRotation(echo.Origin, echo.Rotation);
                echo.Renderer.color = color;
                echo.Renderer.enabled = progress < 1f;
            }
        }

        private void ClearMelody()
        {
            if (_notes == null)
            {
                return;
            }
            for (var index = 0; index < _notes.Length; index++)
            {
                _notes[index].Renderer.enabled = false;
            }
            for (var index = 0; index < _evasionEchoes.Length; index++)
            {
                _evasionEchoes[index].Renderer.enabled = false;
            }
            _melodyRibbon.enabled = false;
            _noteRate = 0f;
            _noteEmission = 0f;
        }

        private void HandleSceneChanged(Scene previous, Scene current)
        {
            ClearMelody();
            _placed = false;
        }

        internal float TakeProjectileVisualSide()
        {
            return _projectileVisualIndex++ % 2 == 0 ? 1f : -1f;
        }

        internal void PlayChargeUpgrade()
        {
            _upgradeStartedAt = _player.Hitstop.ActionTime;
        }

        public void PlayRelease(float charge, Vector3 position, Vector3 direction)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }
            _releaseStrength = charge;
            ClearChargeOrb();
            PlayAccent(position, direction);
        }

        public void PlayEvasionSuccess()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }
            ScatterNotes(tuning.melody.scatterCount, true);
            PlayAccent(transform.position + Vector3.up * 0.15f, _abilities.ActionDirection, HitEffectRequest.Type.Big);
        }

        private void PlayAccent(Vector3 position, Vector3 direction, HitEffectRequest.Type type = HitEffectRequest.Type.Normal)
        {
            var effect = type == HitEffectRequest.Type.Big && tuning.melody.resonanceEffect != null
        ? tuning.melody.resonanceEffect : tuning.visuals.accentEffect;
            if (effect != null)
            {
                effect.Play(new HitEffectRequest(position, direction, 0f, type));
            }
        }

        private void ClearChargeOrb()
        {
            _displayedCharge = 0f;
            _upgradeStartedAt = float.NegativeInfinity;
            if (_orb == null) return;
            _orb.enabled = false;
            _orbRibbon.emitting = false;
            _orbRibbon.enabled = false;
            _orbRibbon.Clear();
            if (_orbNote != null) _orbNote.enabled = false;
            if (_notes != null)
                for (var index = _driftingNoteCount; index < _notes.Length; index++)
                    _notes[index].Renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_orbMesh != null) Destroy(_orbMesh);
        }

        public override void Cancel()
        {
            // Keep the current transform so interrupted gestures blend back into idle.
            ClearChargeOrb();
            _releaseStrength = 0f;
            _previousAction = FluteAbilities.Action.None;
            if (_trail != null)
            {
                _trail.emitting = false;
                _trail.Clear();
            }
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            Cancel();
            ClearMelody();
            _placed = false;
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
            }
        }

        internal static LineRenderer CreateLine(Transform parent, string objectName, Material material, float width)
        {
            var line = new GameObject(objectName).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.gameObject.layer = LayerMask.NameToLayer("WeaponVisual");
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal static void DrawArc(LineRenderer line, Vector3 center, Quaternion rotation,
            float radius, float fraction, Color color)
        {
            const int segments = 40;
            line.positionCount = segments + 1;
            line.startColor = color;
            line.endColor = color;
            for (var index = 0; index <= segments; index++)
            {
                var angle = fraction * index / segments * Mathf.PI * 2f;
                line.SetPosition(index, center + rotation * new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * radius);
            }
        }
    }
}
