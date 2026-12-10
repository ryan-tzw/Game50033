namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.UIElements;

    internal sealed class CharacterCombatHud
    {
        private readonly Player _player;
        private readonly GameplayHudTuning _tuning;
        private readonly PlayerHitReaction _hitReaction;
        private readonly SpriteRenderer _avatar;
        private readonly FluteFlow _flow;
        private readonly FluteAbilities _flute;
        private readonly TromboneAbilities _trombone;
        private readonly CymbalsAbilities _cymbals;
        private readonly VisualElement _abilityRow;
        private readonly VisualElement _dodgeRow;
        private readonly VisualElement _resourceRow;
        private bool _worldMetersVisible;
        private float _resourceValue, _resourceFlash;
        private readonly bool _hasResourceMeter;
        private readonly HudAbilityIcon[] _icons = new HudAbilityIcon[4];
        private readonly PlayerAbility[] _slots = new PlayerAbility[4];
        private readonly PlayerAbilityState[] _previous = new PlayerAbilityState[4];
        private readonly float[] _abilityFlashAt = new float[4];
        private readonly List<float> _dodgeFlashAt = new();
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly GameObject _meters;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private CharacterDefinition _character;
        private PlayerHudPanel _bottomHud;
        private float _lastDodgeRestoreAt = float.NegativeInfinity;
        private float _fullPressureFlashAt = float.NegativeInfinity;
        private bool _pressureWasFull;
        private Camera _camera;
        private Vector3 _world, _anchor;
        private float _rear;
        private bool _visible;
        private bool _downed;
        internal static int VisibleMeterCount { get; private set; }
        private int _revision = -1;
        private Color _accent;

        internal CharacterCombatHud(VisualElement root, VisualElement bottomRow, Player player, GameplayHudTuning tuning)
        {
            _player = player;
            _tuning = tuning;
            _hitReaction = player.GetComponent<PlayerHitReaction>();
            _avatar = _hitReaction != null ? _hitReaction.AvatarRenderer : player.GetComponentInChildren<SpriteRenderer>();
            _flow = player.GetComponent<FluteFlow>();
            _flute = player.Abilities as FluteAbilities;
            _trombone = player.Abilities as TromboneAbilities;
            _cymbals = player.Abilities as CymbalsAbilities;
            _hasResourceMeter = (_flute != null && _flow != null) || _trombone != null;
            _abilityRow = new VisualElement { name = "character-abilities-" + player.PlayerIndex, pickingMode = PickingMode.Ignore };
            _abilityRow.style.position = Position.Absolute;
            _abilityRow.style.flexDirection = FlexDirection.Row;
            root.Insert(root.IndexOf(bottomRow), _abilityRow);
            for (var i = 0; i < _icons.Length; i++)
            {
                _icons[i] = new HudAbilityIcon();
                _abilityRow.Add(_icons[i]);
            }

            _dodgeRow = CreateMeterRow("character-dodge-meters", PaintDodgeMeters);
            if (_hasResourceMeter)
                _resourceRow = CreateMeterRow("character-resource-meter", PaintResourceMeter);

            // capture in the resting-weapon order; composite the surviving ink after scene post-processing.
            _meters = new GameObject("Rear combat meters", typeof(MeshFilter), typeof(MeshRenderer));
            _meters.transform.SetParent(player.transform, false);
            _meters.layer = LayerMask.NameToLayer("WeaponVisual");
            _mesh = new Mesh { name = "Character combat meters" };
            _mesh.MarkDynamic();
            _meters.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _meters.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var shader = tuning.CharacterCombatMeterShader != null
                ? tuning.CharacterCombatMeterShader : Shader.Find("Hidden/Crescendo/CharacterCombatMeter");
            _material = new Material(shader) { name = "Character combat meter ink" };
            renderer.sharedMaterial = _material;
            if (_avatar != null) renderer.sortingLayerID = _avatar.sortingLayerID;

            _meters.SetActive(false);
            player.Movement.DodgeChargeRestored += OnDodgeChargeRestored;
        }

        private VisualElement CreateMeterRow(string name, System.Action<MeshGenerationContext> paint)
        {
            var row = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.generateVisualContent += paint;
            _abilityRow.Add(row);
            return row;
        }

        internal void Refresh(Camera camera, Vector2 panelSize, PlayerHudPanel bottomHud)
        {
            var position = _player.transform.position;
            var rear = _avatar != null && _avatar.flipX ? 1f : -1f;
            if (!_visible || camera != _camera || (position - _world).sqrMagnitude > 9f)
            {
                _anchor = position;
                _rear = rear;
            }
            else
            {
                _anchor = Vector3.Lerp(_anchor, position, Response(_tuning.attachedFollowHalfLife));
                _rear = Mathf.Lerp(_rear, rear, Response(_tuning.attachedFacingHalfLife));
            }

            _camera = camera;
            _world = position;
            var point = camera.WorldToViewportPoint(_anchor);
            if (point.z <= camera.nearClipPlane || panelSize.x <= 0f || panelSize.y <= 0f)
            {
                Hide();
                return;
            }

            _bottomHud = bottomHud;
            var downed = _player.Health.IsDowned;
            var seedFlashes = !_visible || downed || _downed;
            if (seedFlashes)
            {
                _dodgeFlashAt.Clear();
                _lastDodgeRestoreAt = _fullPressureFlashAt = float.NegativeInfinity;
            }
            _downed = downed;
            _abilityRow.EnableInClassList("hud-downed", downed);
            _abilityRow.style.opacity = downed ? _tuning.downedHudOpacity : 1f;
            var now = Time.time;
            var scale = _tuning.attachedScale;
            var iconSize = _tuning.attachedIconSize * scale;
            var iconGap = _tuning.attachedIconGap * scale;
            var character = _player.Character;
            var accent = _player.CharacterTint;
            var restyle = _revision != _tuning.Revision || _character != character || !_accent.Equals(accent);
            for (var i = 0; i < _icons.Length; i++)
            {
                var slot = bottomHud.AbilityAt(i);
                if (restyle || _slots[i] != slot)
                {
                    _slots[i] = slot;
                    _icons[i].ConfigureAttached(_tuning, iconSize);
                    _icons[i].style.marginRight = i < _icons.Length - 1 ? iconGap : 0f;
                    var preview = character != null ? character.GetAbilityPreview(slot) : default;
                    _icons[i].SetAppearance(accent, preview.icon, character != null ? character.AbilityPalette : null,
                        false, string.Empty, null, false);
                }

                var index = (int)slot;
                var state = _player.Abilities != null ? _player.Abilities.GetAbilityState(slot) : default;
                var previous = _previous[index];
                // Keep Guitar's combo timing out of the attached HUD and its recharge feedback.
                var hideCooldown = slot == PlayerAbility.Primary && _player.Abilities is GuitarAbilities;
                if (seedFlashes || hideCooldown)
                {
                    _abilityFlashAt[index] = float.NegativeInfinity;
                }
                // A fresh cast can replace a deadline on the frame the previous cooldown completes.
                // Clearing a cooldown writes zero, which does not count as a recharge.
                else if (state.Supported && (state.ChargeRestorations != previous.ChargeRestorations ||
                    (previous.Remaining > 0f && previous.CooldownDeadline > 0f &&
                    now >= previous.CooldownDeadline && state.CooldownDeadline >= previous.CooldownDeadline)))
                {
                    _abilityFlashAt[index] = now;
                }
                _previous[index] = state;

                var showReady = hideCooldown || slot == PlayerAbility.Secondary && _cymbals != null && _cymbals.CanRecast;
                var flash = _tuning.abilityIconFlash.Evaluate(now - _abilityFlashAt[index]);
                _icons[i].SetAttachedState(state, showReady);
                _icons[i].SetRechargeFlash(flash);
                bottomHud.SetRechargeFlash(i, flash);
            }
            bottomHud.SetDodgeRechargeFlash(_tuning.dodgeMeterFlash.Evaluate(now - _lastDodgeRestoreAt));
            _revision = _tuning.Revision;
            _accent = accent;
            _character = character;
            if (!_visible)
            {
                _abilityRow.style.display = DisplayStyle.Flex;
            }
            var debug = _player.Session?.Debug;
            var dodgeBeside = debug?.DashMetersBesideCharacter == true;
            var resourceBeside = debug?.ResourceMeterBesideCharacter == true;
            var resourceAbove = _hasResourceMeter && !resourceBeside;
            var resourceRowOffset = (_tuning.attachedResourceRowGap + ResourceThickness) * scale;
            var abilityWidth = AbilityRowWidth * scale;
            var abilityTop = (1f - point.y) * panelSize.y + _tuning.attachedAbilityOffset.y * scale - iconSize * 0.5f;
            if (resourceAbove)
            {
                if (_avatar != null && _avatar.sprite != null)
                {
                    // The avatar shader projects its local sprite Y along the camera's up axis.
                    var spriteScale = _avatar.transform.TransformVector(Vector3.up).magnitude;
                    var bounds = _avatar.sprite.bounds;
                    var localBottom = _avatar.flipY ? -bounds.max.y : bounds.min.y;
                    var spriteBottom = _avatar.transform.position + camera.transform.up * (localBottom * spriteScale);
                    var spriteBottomY = (1f - camera.WorldToViewportPoint(spriteBottom).y) * panelSize.y;
                    abilityTop = Mathf.Max(abilityTop, spriteBottomY + _tuning.attachedResourceRowGap * scale);
                }
                abilityTop += resourceRowOffset;
            }
            _abilityRow.style.left = point.x * panelSize.x + _tuning.attachedAbilityOffset.x * scale - abilityWidth * 0.5f;
            _abilityRow.style.top = abilityTop;

            var count = _player.Movement.MaxDodgeCharges;
            var dodgeWidth = Mathf.Max(0f, DodgeStackHeight(count) + count * MeterSlant(_tuning.attachedDodgeHeight));
            LayoutMeterRow(_dodgeRow, !dodgeBeside, abilityWidth, dodgeWidth, _tuning.attachedDodgeWidth,
                iconSize + _tuning.attachedDodgeRowGap * scale);

            if (_hasResourceMeter)
            {
                UpdateResource(now);
                LayoutMeterRow(_resourceRow, resourceAbove, abilityWidth, AbilityRowWidth, ResourceThickness,
                    -resourceRowOffset);
            }

            var showWorldMeters = (dodgeBeside && count > 0) || (_hasResourceMeter && resourceBeside);
            if (showWorldMeters) DrawWorldMeters(camera, panelSize, point, now, dodgeBeside, resourceBeside);
            SetWorldMetersVisible(showWorldMeters);
            _visible = true;
        }

        private void LayoutMeterRow(VisualElement row, bool show, float abilityWidth, float width, float height, float top)
        {
            row.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            var scale = _tuning.attachedScale;
            row.style.left = (abilityWidth - width * scale) * 0.5f;
            row.style.top = top;
            row.style.width = width * scale;
            row.style.height = height * scale;
            row.MarkDirtyRepaint();
        }

        private float DodgeStackHeight(int count) =>
            count * (_tuning.attachedDodgeHeight + _tuning.attachedDodgeGap) - _tuning.attachedDodgeGap;

        private float MeterSlant(float length) => Mathf.Min(_tuning.attachedMeterSlant, length * 0.3f);
        private float AbilityRowWidth =>
            _tuning.attachedIconSize * _icons.Length + _tuning.attachedIconGap * (_icons.Length - 1);

        // The slanted end is part of the visible width.
        private float ResourceRowLength => Mathf.Max(AbilityRowWidth - _tuning.attachedMeterSlant, AbilityRowWidth / 1.3f);

        private float SideResourceLength => _tuning.attachedResourceHeight > 0f
            ? _tuning.attachedResourceHeight : Mathf.Max(4f, DodgeStackHeight(_player.Movement.MaxDodgeCharges));
        private float ResourceThickness => _tuning.attachedResourceWidth + (_flute != null ? 3f : 0f);

        private void PaintDodgeMeters(MeshGenerationContext context)
        {
            if (!_visible || !_player) return;
            ClearGeometry();
            DrawDodgeMeters(Time.time, forUi: true);
            PaintMeterGeometry(context);
        }

        private void PaintResourceMeter(MeshGenerationContext context)
        {
            if (!_visible || !_player) return;
            ClearGeometry();
            DrawResourceMeter(forUi: true);
            PaintMeterGeometry(context);
        }

        private void DrawDodgeMeters(float now, bool forUi)
        {
            var movement = _player.Movement;
            var count = movement.MaxDodgeCharges;
            while (_dodgeFlashAt.Count < count) _dodgeFlashAt.Add(float.NegativeInfinity);
            var cream = _tuning.Foreground;
            var mutedCream = Color.Lerp(cream, _tuning.Ink, 0.27f);
            var recharge = Mathf.Clamp01(1f - movement.DodgeRechargeRemaining / movement.DodgeRechargeTime);
            var thickness = _tuning.attachedDodgeWidth;
            var length = _tuning.attachedDodgeHeight;
            var step = length + (forUi ? MeterSlant(length) : 0f) + _tuning.attachedDodgeGap;
            var x = forUi ? thickness * 0.5f : _rear * _tuning.attachedDodgeOffset;
            var bottom = forUi ? 0f : _tuning.attachedMeterBottom;
            for (var i = 0; i < count; i++)
            {
                var fraction = i < movement.DodgeCharges ? 1f : i == movement.DodgeCharges ? recharge : 0f;
                var flash = _tuning.dodgeMeterFlash.Evaluate(now - _dodgeFlashAt[i]);
                var fill = i < movement.DodgeCharges ? cream : mutedCream;
                AddMeter(x, bottom + i * step, thickness, length, fraction, fill, flash, forUi);
            }
        }

        private void PaintMeterGeometry(MeshGenerationContext context)
        {
            if (_vertices.Count == 0) return;
            var mesh = context.Allocate(_vertices.Count, _triangles.Count);
            var scale = _tuning.attachedScale;
            for (var i = 0; i < _vertices.Count; i++)
            {
                var point = _vertices[i];
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(point.y * scale, point.x * scale, Vertex.nearZ),
                    tint = _colors[i]
                });
            }
            foreach (var index in _triangles) mesh.SetNextIndex((ushort)index);
        }

        private void ClearGeometry()
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
        }

        private void UpdateResource(float now)
        {
            _resourceValue = _trombone != null ? Mathf.Clamp01(_trombone.PressureNormalized) : _flow.Normalized;
            if (_trombone == null) return;
            var full = _resourceValue >= 1f;
            if (_visible && !_downed && full && !_pressureWasFull) _fullPressureFlashAt = now;
            _pressureWasFull = full;
            _resourceFlash = _tuning.fullPressureFlash.Evaluate(now - _fullPressureFlashAt);
        }

        private void DrawResourceMeter(bool forUi)
        {
            var length = forUi ? ResourceRowLength : SideResourceLength;
            var bottom = forUi ? 0f : _tuning.attachedMeterBottom
                + (DodgeStackHeight(_player.Movement.MaxDodgeCharges) - length) * 0.5f;
            var x = forUi ? ResourceThickness * 0.5f : _rear * _tuning.attachedResourceOffset;
            AddMeter(x, bottom, _tuning.attachedResourceWidth, length, _resourceValue, _accent, _resourceFlash, forUi);
            if (_flow == null || _flute == null) return;
            var cost = Mathf.Clamp01(_flute.SpecialFlowCost / Mathf.Max(0.01f, _flow.Maximum));
            var marker = bottom + length * cost;
            var halfMarker = forUi ? Mathf.Min(0.65f, length * 0.5f) : 0.65f;
            if (forUi) marker = Mathf.Clamp(marker, halfMarker, length - halfMarker);
            AddRoundedQuadrilateral(x, marker - halfMarker, ResourceThickness, halfMarker * 2f,
                forUi ? MeterSlant(length) : _tuning.attachedMeterSlant, 0f, 1f, _tuning.Foreground, forUi);
        }

        private void DrawWorldMeters(Camera camera, Vector2 panelSize, Vector3 point, float now,
            bool drawDodge, bool drawResource)
        {
            ClearGeometry();
            if (drawDodge) DrawDodgeMeters(now, forUi: false);
            if (drawResource && _hasResourceMeter) DrawResourceMeter(forUi: false);

            // project to the avatar's depth to keep sizing matched to the panel at any camera zoom.
            var avatarDepth = _avatar != null ? camera.WorldToViewportPoint(_avatar.bounds.center).z : point.z;
            var depth = Mathf.Max(avatarDepth + 0.35f, point.z + 0.05f);
            var origin = camera.ViewportToWorldPoint(new Vector3(point.x, point.y, depth));
            var dx = camera.ViewportToWorldPoint(new Vector3(point.x + _tuning.attachedScale / panelSize.x, point.y, depth)) - origin;
            var dy = camera.ViewportToWorldPoint(new Vector3(point.x, point.y + _tuning.attachedScale / panelSize.y, depth)) - origin;
            var metersTransform = _meters.transform;
            metersTransform.SetPositionAndRotation(origin, camera.transform.rotation);
            var localDx = metersTransform.InverseTransformVector(dx);
            var localDy = metersTransform.InverseTransformVector(dy);
            for (var i = 0; i < _vertices.Count; i++)
                _vertices[i] = localDx * _vertices[i].x + localDy * _vertices[i].y;
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void AddMeter(float x, float bottom, float width, float height, float fraction, Color fill, float flash, bool forUi = false)
        {
            var border = Mathf.Min(_tuning.attachedMeterOutline, Mathf.Min(width, height) * 0.3f);
            var radius = _tuning.attachedMeterRadius;
            var slant = Mathf.Min(_tuning.attachedMeterSlant, height * 0.3f);
            var cream = _tuning.Foreground;
            AddRoundedQuadrilateral(x, bottom, width, height, slant, radius, 1f, cream, forUi);
            var insetSlant = slant * (width - 2f * border) / width;
            var insetHeight = height - 2f * border;
            var insetWidth = width - 2f * border;
            var insetRadius = Mathf.Max(0f, radius - border);
            var ink = _tuning.Ink;
            AddRoundedQuadrilateral(x, bottom + border, insetWidth, insetHeight, insetSlant,
                insetRadius, 1f, Color.Lerp(ink, cream, flash * 0.45f), forUi);
            if (fraction > 0f)
            {
                var fillColor = Color.Lerp(fill, cream, flash);
                // A brief slightly brighter cream makes the flash visible even on a fully cream fill.
                fillColor = Color.Lerp(fillColor, Color.white, flash * 0.6f);
                AddRoundedQuadrilateral(x, bottom + border, insetWidth, insetHeight, insetSlant,
                    insetRadius, fraction, fillColor, forUi);
            }
        }

        private void AddRoundedQuadrilateral(float x, float bottom, float width, float height, float slant,
            float radius, float fraction, Color color, bool forUi = false)
        {
            if (_downed)
            {
                var value = color.grayscale;
                color = new Color(value, value, value, color.a * (forUi ? 1f : _tuning.downedHudOpacity));
            }
            var left = x - width * 0.5f;
            var right = x + width * 0.5f;
            var top = height * fraction;
            // The leading edge stays parallel to the track ends throughout the recharge.
            _corners[0] = new Vector2(left, bottom);
            _corners[1] = new Vector2(left, bottom + top);
            _corners[2] = new Vector2(right, bottom + top + slant);
            _corners[3] = new Vector2(right, bottom + slant);

            if (top <= 0f) return;
            var vertexColor = !forUi && QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
            var start = _vertices.Count;
            for (var i = 0; i < _corners.Length; i++)
            {
                var corner = _corners[i];
                var before = _corners[(i + 3) % 4] - corner;
                var after = _corners[(i + 1) % 4] - corner;
                var r = Mathf.Min(radius, Mathf.Min(before.magnitude, after.magnitude) * 0.44f);
                var a = corner + before.normalized * r;
                var b = corner + after.normalized * r;
                var steps = r > 0.01f ? 4 : 0;
                for (var j = 0; j <= steps; j++)
                {
                    var t = steps > 0 ? (float)j / steps : 0f;
                    var vertex = Vector2.Lerp(Vector2.Lerp(a, corner, t), Vector2.Lerp(corner, b, t), t);
                    _vertices.Add(vertex);
                    _colors.Add(vertexColor);
                }
            }
            for (var i = start + 1; i < _vertices.Count - 1; i++)
            {
                _triangles.Add(start);
                _triangles.Add(i);
                _triangles.Add(i + 1);
            }
        }

        private static float Response(float halfLife) => halfLife > 0f ? 1f - Mathf.Pow(0.5f, Time.deltaTime / halfLife) : 1f;

        private void OnDodgeChargeRestored(int charge)
        {
            if (!_visible || _player.Health.IsDowned || !_player.HasActiveInput) return;
            while (_dodgeFlashAt.Count <= charge) _dodgeFlashAt.Add(float.NegativeInfinity);
            _lastDodgeRestoreAt = _dodgeFlashAt[charge] = Time.time;
            if (_hitReaction != null) _hitReaction.PlayDodgeRecharge(_tuning);
        }

        private void SetWorldMetersVisible(bool visible)
        {
            if (_worldMetersVisible == visible) return;
            _worldMetersVisible = visible;
            VisibleMeterCount += visible ? 1 : -1;
            if (_meters != null) _meters.SetActive(visible);
        }

        internal void Hide()
        {
            SetWorldMetersVisible(false);
            _visible = false;
            _abilityRow.style.display = DisplayStyle.None;
            _dodgeFlashAt.Clear();
            _lastDodgeRestoreAt = float.NegativeInfinity;
            _fullPressureFlashAt = float.NegativeInfinity;
            _pressureWasFull = false;
            _bottomHud?.ClearRechargeFlashes();
            _bottomHud = null;
            if (_hitReaction != null) _hitReaction.ClearDodgeRecharge();
        }

        internal void Dispose()
        {
            if (_player != null && _player.Movement != null)
                _player.Movement.DodgeChargeRestored -= OnDodgeChargeRestored;
            Hide();
            _abilityRow.RemoveFromHierarchy();
            Object.Destroy(_meters);
            Object.Destroy(_mesh);
            Object.Destroy(_material);
        }
    }
}
