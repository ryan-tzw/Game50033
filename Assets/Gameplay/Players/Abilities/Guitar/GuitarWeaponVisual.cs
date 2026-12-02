namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Player))]
    public sealed class GuitarWeaponVisual : FloatingWeaponVisual
    {
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private SpriteRenderer weaponSprite;
        [SerializeField] private Material restingMaterial;
        [SerializeField] private Material attackMaterial;
        [SerializeField] private GuitarTuning tuning;

        private Player _player;
        private Camera _camera;
        private bool _strumming;
        private PlayerAttackPhase _strumPhase;
        private float _strumProgress, _strumElapsed, _strumDuration, _strumStartAngle;
        private Vector3 _strumStartOffset;
        private bool _smashing;
        private PlayerAttackPhase _smashPhase;
        private float _smashProgress, _smashImpactFraction, _smashStartAngle, _smashStartHeight;
        private bool _posing;
        private bool _active;
        private bool _placed;
        private Vector3 _direction = Vector3.forward;
        private float _angle;
        private float _height;
        private float _emphasis = 1f;
        private float _visualAngle;
        private Vector2 _gripPoint;
        private MaterialPropertyBlock _properties;
        private static readonly int SpriteFlatDepthId = Shader.PropertyToID("_SpriteFlatDepth");
        private static readonly int SpriteRotationId = Shader.PropertyToID("_SpriteRotation");
        private static readonly int SpritePivotId = Shader.PropertyToID("_SpritePivot");
        private static readonly int SpriteDepthPlaneId = Shader.PropertyToID("_SpriteDepthPlane");

        private void Awake()
        {
            _player = GetComponent<Player>();
        }

        private void OnEnable()
        {
            if (tuning == null || restingMaterial == null || attackMaterial == null)
            {
                Debug.LogError("GuitarWeaponVisual requires tuning and both resting/attack materials.", this);
                enabled = false;
                return;
            }
            _properties ??= new MaterialPropertyBlock();
        }

        public void SetSwingPose(Vector3 direction, float angle, float height, bool active, float emphasis)
        {
            _strumming = false;
            _smashing = false;
            _posing = true;
            _direction = direction;
            _angle = angle;
            _height = height;
            _active = active;
            _emphasis = emphasis;
        }

        public void SetStrumPose(Vector3 direction, PlayerAttackPhase phase, float progress, float vibrationElapsed, float vibrationDuration)
        {
            if (!_strumming)
            {
                _strumStartAngle = _visualAngle + tuning.weapon.spriteOutwardAngle;
                _strumStartOffset = weaponPivot != null ? weaponPivot.position - transform.position : Vector3.up * tuning.weapon.gripOffset.y;
            }
            _strumming = true;
            _smashing = false;
            _posing = true;
            _direction = direction;
            _strumPhase = phase;
            _strumProgress = progress;
            _strumElapsed = vibrationElapsed;
            _strumDuration = vibrationDuration;
            _active = phase == PlayerAttackPhase.Active;
            _emphasis = 1f;
        }

        public void SetSmashPose(Vector3 direction, PlayerAttackPhase phase, float progress, float impactFraction)
        {
            _strumming = false;
            if (!_smashing)
            {
                _smashStartAngle = _visualAngle + tuning.weapon.spriteOutwardAngle;
                _smashStartHeight = weaponPivot != null ? weaponPivot.position.y - transform.position.y : tuning.weapon.gripOffset.y;
            }
            _smashing = true;
            _posing = true;
            _direction = direction;
            _smashPhase = phase;
            _smashProgress = progress;
            _smashImpactFraction = impactFraction;
            _active = phase == PlayerAttackPhase.Active;
            _emphasis = 1f;
        }

        public override void Cancel()
        {
            _strumming = false;
            _smashing = false;
            _posing = false;
            _active = false;
        }

        private void LateUpdate()
        {
            if (weaponPivot == null || weaponSprite == null) return;
            var weapon = tuning.weapon;
            if (_camera == null) _camera = Camera.main;

            // var visible = _player.isActiveAndEnabled && _player.HasActiveInput;
            var visible = CanShowCarriedWeapon(_player);
            weaponSprite.enabled = visible;
            if (!visible)
            {
                _placed = false;
                return;
            }
            // show the impact pose on its request frame, then hold all weapon motion during stopped frames.
            if (_player.Hitstop.IsStopped && _player.Hitstop.ActionDeltaTime <= 0f) return;

            var facing = _player.AimDirection;
            if (_camera == null) return;

            var handSide = Vector3.Dot(facing, _camera.transform.right) >= -0.0001f ? 1f : -1f;
            var position = transform.position + Vector3.up * weapon.gripOffset.y
                + _camera.transform.right * (weapon.gripOffset.x * handSide) + facing * weapon.gripOffset.z;
            var restingPosition = position;
            var radial = Quaternion.AngleAxis(_angle, Vector3.up) * _direction;
            if (_posing) position = transform.position + Vector3.up * _height;

            var strumVibration = 0f;
            if (_strumming)
            {
                var secondary = tuning.secondary;
                var sign = Vector3.Dot(_direction, _camera.transform.right) >= -0.0001f ? 1f : -1f;
                var playingAngle = sign > 0f ? 180f - secondary.strumAngle : secondary.strumAngle;
                var playingPosition = transform.position + _camera.transform.right * (secondary.strumOffset.x * sign)
                    + Vector3.up * secondary.strumOffset.y + _direction * secondary.strumOffset.z;
                var outwardAngle = playingAngle;
                position = playingPosition;
                if (_strumPhase == PlayerAttackPhase.Windup)
                {
                    var prepare = Mathf.SmoothStep(0f, 1f, _strumProgress);
                    outwardAngle = _strumStartAngle + Mathf.DeltaAngle(_strumStartAngle, playingAngle) * prepare;
                    position = Vector3.Lerp(transform.position + _strumStartOffset, playingPosition, prepare);
                }
                else
                {
                    var remaining = 1f - Mathf.Clamp01(_strumElapsed / Mathf.Max(0.001f, _strumDuration));
                    strumVibration = Mathf.Sin(_strumElapsed * secondary.strumFrequency * 2f * Mathf.PI)
                        * secondary.strumAmplitude * Mathf.Pow(remaining, secondary.strumDecay);
                    if (_strumPhase == PlayerAttackPhase.Recovery)
                    {
                        var settle = Mathf.SmoothStep(0f, 1f, _strumProgress);
                        var rest = Mathf.Atan2(-Vector3.Dot(facing, _camera.transform.up),
                            -Vector3.Dot(facing, _camera.transform.right)) * Mathf.Rad2Deg - weapon.restingAngleOffset * handSide;
                        outwardAngle = playingAngle + Mathf.DeltaAngle(playingAngle, rest) * settle;
                        position = Vector3.Lerp(playingPosition, restingPosition, settle);
                    }
                }
                radial = _camera.transform.right * Mathf.Cos(outwardAngle * Mathf.Deg2Rad)
                    + _camera.transform.up * Mathf.Sin(outwardAngle * Mathf.Deg2Rad);
            }

            var windupShake = 0f;
            if (_smashing)
            {
                var special = tuning.special;
                var screen = new Vector2(Vector3.Dot(_direction, _camera.transform.right), Vector3.Dot(_direction, _camera.transform.up));
                var sign = screen.x >= -0.0001f ? 1f : -1f;
                var forward = Mathf.Atan2(screen.y, screen.x) * Mathf.Rad2Deg;
                var drawnBack = forward + (180f - special.backwardTilt) * sign;
                var landed = forward + special.impactTilt * sign;
                float outwardAngle;
                float height;
                var backwardOffset = 0f;
                if (_smashPhase == PlayerAttackPhase.Windup)
                {
                    var raise = special.raiseEasing.Evaluate(Mathf.Clamp01(_smashProgress / Mathf.Max(0.01f, special.raiseFraction)));
                    outwardAngle = _smashStartAngle + Mathf.DeltaAngle(_smashStartAngle, drawnBack) * raise;
                    height = Mathf.LerpUnclamped(_smashStartHeight, special.raisedGripHeight, raise);
                    backwardOffset = special.windupBackwardOffset * raise;
                    // hold each noise sample briefly; the action clock keeps it frozen during hitstop.
                    var sample = Mathf.Floor(_player.Hitstop.ActionTime * special.windupShakeFrequency);
                    windupShake = (Mathf.PerlinNoise(sample * 1.73f, _player.GetInstanceID() * 0.01f) * 2f - 1f)
                        * special.windupShakeAngle * Mathf.Clamp01(_smashProgress);
                }
                else if (_smashPhase == PlayerAttackPhase.Active)
                {
                    var swing = special.swingEasing.Evaluate(Mathf.Clamp01(_smashProgress / Mathf.Max(0.01f, _smashImpactFraction)));
                    // follow the overhead arc even when it is longer than the shortest angular path.
                    outwardAngle = Mathf.LerpUnclamped(drawnBack, landed, swing);
                    height = Mathf.LerpUnclamped(special.raisedGripHeight, special.gripHeight, swing);
                    backwardOffset = special.windupBackwardOffset * (1f - swing);
                }
                else
                {
                    var settle = special.recoveryEasing.Evaluate(_smashProgress);
                    var rest = forward + 180f - weapon.restingAngleOffset * sign;
                    outwardAngle = landed + Mathf.DeltaAngle(landed, rest) * settle;
                    height = Mathf.LerpUnclamped(special.gripHeight, weapon.gripOffset.y, settle);
                }
                // lift the grip and rotate the sprite through a screen-space overhead arc, including north/south aims.
                // the sprite is projected for presentation, independently of damage geometry.
                radial = _camera.transform.right * Mathf.Cos(outwardAngle * Mathf.Deg2Rad)
                    + _camera.transform.up * Mathf.Sin(outwardAngle * Mathf.Deg2Rad);
                position = transform.position + Vector3.up * height - _direction * backwardOffset;
            }

            // use the neck at rest, blending to the external swing pivot during windup.
            var blend = !_placed || _active ? 1f : 1f - Mathf.Exp(-weapon.followSharpness * _player.Hitstop.ActionDeltaTime);
            weaponPivot.position = Vector3.Lerp(weaponPivot.position, position, blend);
            var targetGrip = _posing ? weapon.spriteGripPoint : weapon.restingGripPoint;
            if (_strumming)
            {
                targetGrip = tuning.secondary.strumGripPoint;
                if (_strumPhase == PlayerAttackPhase.Recovery)
                    targetGrip = Vector2.Lerp(targetGrip, weapon.restingGripPoint, Mathf.SmoothStep(0f, 1f, _strumProgress));
            }
            if (_smashing && _smashPhase == PlayerAttackPhase.Recovery)
                targetGrip = Vector2.Lerp(weapon.spriteGripPoint, weapon.restingGripPoint,
                    tuning.special.recoveryEasing.Evaluate(_smashProgress));
            _gripPoint = Vector2.Lerp(_gripPoint, targetGrip, blend);
            var scale = weapon.spriteScale * (_posing ? _emphasis : 1f);
            weaponSprite.transform.localScale = Vector3.one * scale;
            weaponSprite.transform.localPosition = -(Vector3)_gripPoint * scale;
            weaponSprite.transform.localRotation = Quaternion.identity;
            var material = _posing ? attackMaterial : restingMaterial;
            if (weaponSprite.sharedMaterial != material) weaponSprite.sharedMaterial = material;

            // tilt the backward direction by a fixed screen-space angle, mirrored when facing left.
            var screenDirection = _posing
                ? new Vector2(Vector3.Dot(radial, _camera.transform.right), Vector3.Dot(radial, _camera.transform.up))
                : new Vector2(-Vector3.Dot(facing, _camera.transform.right), -Vector3.Dot(facing, _camera.transform.up));
            var spriteAngle = Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg - weapon.spriteOutwardAngle;
            if (!_posing) spriteAngle -= weapon.restingAngleOffset * handSide;
            var rotationBlend = !_placed || _active ? 1f : 1f - Mathf.Exp(-weapon.rotationSharpness * _player.Hitstop.ActionDeltaTime);
            _visualAngle = Mathf.LerpAngle(_visualAngle, spriteAngle, rotationBlend);

            // keep shake separate from the smoothed pose so offsets cannot accumulate or leak into the downstroke.
            var displayedAngle = _visualAngle + windupShake;

            // the original flat geometry still supplies shadow casting.
            var worldDirection = _posing ? radial : -facing;
            if ((!_posing || _smashing || _strumming) && Mathf.Abs(_camera.transform.forward.y) > 0.001f)
            {
                // project the already-smoothed visible direction onto XZ along the camera's view rays.
                // this keeps the idle shadow geometry on the same axis instead of smoothing it a second time.
                var visibleAngle = (displayedAngle + weapon.spriteOutwardAngle) * Mathf.Deg2Rad;
                worldDirection = _camera.transform.right * Mathf.Cos(visibleAngle) + _camera.transform.up * Mathf.Sin(visibleAngle);
                worldDirection -= _camera.transform.forward * (worldDirection.y / _camera.transform.forward.y);
                worldDirection.y = 0f;
            }
            var yaw = weapon.spriteOutwardAngle - Mathf.Atan2(worldDirection.z, worldDirection.x) * Mathf.Rad2Deg;
            var rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            weaponPivot.rotation = _posing ? Quaternion.Slerp(weaponPivot.rotation, rotation, rotationBlend) : rotation;
            // apply vibration after the final pivot rotation, from the base pose each frame; it cannot accumulate.
            weaponSprite.transform.localPosition += weaponPivot.InverseTransformVector(_camera.transform.up * strumVibration);
            weaponSprite.GetPropertyBlock(_properties);
            _properties.SetFloat(SpriteFlatDepthId, 2f);
            _properties.SetFloat(SpriteRotationId, displayedAngle);
            _properties.SetVector(SpritePivotId, new Vector4(_gripPoint.x, _gripPoint.y, 0f, 0f));
            // the avatar's unrotated sprite sits on the player's local XY plane.
            var normal = transform.forward;
            _properties.SetVector(SpriteDepthPlaneId, new Vector4(normal.x, normal.y, normal.z,
                Vector3.Dot(normal, transform.position)));
            weaponSprite.SetPropertyBlock(_properties);
            _placed = true;
        }

        private void OnDisable()
        {
            Cancel();
            if (weaponSprite != null) weaponSprite.enabled = false;
        }
    }
}
