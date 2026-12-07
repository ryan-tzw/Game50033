namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Rendering;

    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LockOnIndicator : MonoBehaviour
    {
        [SerializeField] private LockOnIndicatorTuning tuning;

        private Behaviour _target;
        private LockOnIndicatorAnchor _anchor;
        private Collider _collider;
        private CombatHurtbox _hurtbox;
        private float _footprintRadius;
        private readonly Player[] _players = new Player[4];
        private readonly float[] _acquiredAt = new float[4];
        private readonly Vector4[] _colors = new Vector4[4];
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;

        private static readonly int ColorsId = Shader.PropertyToID("_CharacterTints");
        private static readonly int ScalesId = Shader.PropertyToID("_PlayerScales");
        private static readonly int FadesId = Shader.PropertyToID("_PlayerFades");
        private static readonly int CountId = Shader.PropertyToID("_PlayerCount");
        private static readonly int ArcsId = Shader.PropertyToID("_ArcsPerPlayer");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        private static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        private void OnEnable()
        {
            _renderer = GetComponent<MeshRenderer>();
            _properties ??= new MaterialPropertyBlock();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        internal void Follow(Behaviour target)
        {
            _target = target;
            _anchor = target.GetComponent<LockOnIndicatorAnchor>();
            _collider = target.GetComponent<Collider>();
            if (_collider && (!_collider.enabled || _collider.isTrigger)) _collider = null;
            _hurtbox = target.GetComponent<CombatHurtbox>();
            if (_collider)
            {
                var extents = _collider.bounds.extents;
                _footprintRadius = Mathf.Max(extents.x, extents.z);
            }
            else if (_hurtbox && _hurtbox.isActiveAndEnabled)
                _hurtbox.GetWorldCapsule(out _, out _, out _footprintRadius);
        }

        internal bool HasPlayers => Array.Exists(_players, static player => player != null);

        internal void SetPlayer(Player player, bool selected)
        {
            if (ReferenceEquals(player, null)) return;
            var slot = player.PlayerIndex;
            if (slot < 0 || slot >= _players.Length) return;
            if (selected)
            {
                if (ReferenceEquals(_players[slot], player)) return;
                _players[slot] = player;
                _acquiredAt[slot] = Time.time;
            }
            else if (ReferenceEquals(_players[slot], player)) _players[slot] = null;
        }

        private void LateUpdate()
        {
            if (_renderer == null || tuning == null || Application.isPlaying && !AttackTargeting.IsValidTarget(_target))
            {
                if (_renderer != null) _renderer.enabled = false;
                return;
            }

            var count = 0;
            var scales = Vector4.one;
            var fades = Vector4.zero;
            for (var slot = 0; slot < 4; slot++)
            {
                var player = _players[slot];
                var preview = !Application.isPlaying && (tuning.editorPreviewPlayers & (1 << slot)) != 0;
                if (!preview && (player == null || !ReferenceEquals(player.AutoTarget, _target))) continue;

                var progress = preview || tuning.acquireDuration <= 0f ? 1f
                    : Mathf.Clamp01((Time.time - _acquiredAt[slot]) / tuning.acquireDuration);
                var eased = progress * progress * (3f - 2f * progress);
                scales[count] = Mathf.Lerp(Mathf.Max(1f, tuning.acquireScale), 1f, eased);
                fades[count] = eased;
                _colors[count] = preview ? Color.white : player.CharacterTint;
                count++;
            }
            _renderer.enabled = count > 0;
            if (count == 0) return;

            // compact active slots in identity order: all arcs are evenly spaced for every player count.
            // the acquisition clock belongs to the identity slot, so redistribution never restarts existing fades.
            var radius = _anchor && _anchor.WorldRadius > 0f ? _anchor.WorldRadius
                : Mathf.Max(tuning.radius, _footprintRadius + tuning.footprintClearance);
            var thickness = Mathf.Max(0.001f, tuning.thickness);
            var extent = (radius + thickness) * Mathf.Max(1f, tuning.acquireScale);
            transform.SetPositionAndRotation(FeetPosition() + Vector3.up * tuning.groundOffset, Quaternion.Euler(90f, 0f, 0f));
            transform.localScale = Vector3.one * (extent * 2f);
            _properties.SetVectorArray(ColorsId, _colors);
            _properties.SetVector(ScalesId, scales);
            _properties.SetVector(FadesId, fades);
            _properties.SetFloat(CountId, count);
            _properties.SetFloat(ArcsId, Mathf.Clamp(tuning.arcsPerPlayer, 1, 8));
            _properties.SetFloat(RadiusId, radius / extent);
            _properties.SetFloat(ThicknessId, thickness / extent);
            _properties.SetFloat(CoverageId, Mathf.Clamp(tuning.coverage, 0.05f, 0.95f));
            _properties.SetFloat(RotationId, tuning.rotationDegrees * Mathf.Deg2Rad);
            _properties.SetFloat(OpacityId, Mathf.Clamp01(tuning.opacity));
            _renderer.SetPropertyBlock(_properties);
        }

        private Vector3 FeetPosition()
        {
            if (_anchor && _anchor.Feet) return _anchor.Feet.position;
            if (_collider && _collider.enabled)
            {
                var bounds = _collider.bounds;
                return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            if (_hurtbox && _hurtbox.isActiveAndEnabled)
            {
                _hurtbox.GetWorldCapsule(out var bottom, out var top, out var radius);
                return new Vector3(_hurtbox.WorldCenter.x, Mathf.Min(bottom.y, top.y) - radius, _hurtbox.WorldCenter.z);
            }
            return _target ? _target.transform.position : new Vector3(transform.position.x, 0f, transform.position.z);
        }

        private void OnDisable()
        {
            if (_renderer != null) _renderer.enabled = false;
        }
    }
}
