namespace Game50033
{
    using UnityEngine;

    // presentation only: every strike is shaped so a swinging cymbal reaches the shared hitting point
    // exactly when the approach ends, which is when CymbalsAbilities resolves damage.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Player))]
    public sealed class CymbalsWeaponVisual : FloatingWeaponVisual
    {
        [SerializeField] private SpriteRenderer leftCymbal;
        [SerializeField] private SpriteRenderer rightCymbal;
        [Tooltip("Trail children of each cymbal, on the PixelWorldVFX layer. Optional.")]
        [SerializeField] private TrailRenderer leftTrail;
        [SerializeField] private TrailRenderer rightTrail;
        [SerializeField] private CymbalsTuning tuning;
        [SerializeField] private CymbalsCrashWaves crashWaves;
        [SerializeField] private CymbalsParryShield parryShield;

        private Player _player;
        private bool _posing;
        private bool _placed;
        private int _hitIndex = -1;
        private Vector3 _direction = Vector3.forward;
        private CymbalsAbilities.Phase _phase;
        private float _progress;
        private bool _windupCaptured;
        private Vector3 _leftWindupFrom;
        private Vector3 _rightWindupFrom;

        // cymbal throw: the right cymbal follows the gameplay-owned flight position.
        private enum ThrowPose { None, Windup, Flying }
        private ThrowPose _throwPose;
        private Vector3 _throwDirection = Vector3.forward;
        private float _throwWindupProgress;
        private Vector3 _thrownPosition;
        private float _thrownSpeed;
        private bool _apexFlash;
        private bool _charging;
        private Vector3 _chargeDirection = Vector3.forward;
        private float _spinAngle;
        private MaterialPropertyBlock _rightProperties;

        // crash: both cymbals rise overhead, then slam together at the hitting point.
        private bool _crashPosing;
        private bool _crashCaptured;
        private Vector3 _crashDirection = Vector3.forward;
        private CymbalsAbilities.Phase _crashPhase;
        private float _crashProgress;
        private Vector3 _leftCrashFrom;
        private Vector3 _rightCrashFrom;

        // parry: both cymbals held together in front, following the aim; arcs pulse out from them.
        private bool _parryPosing;
        private bool _parryCaptured;
        private Vector3 _parryDirection = Vector3.forward;
        private float _parryProgress;
        private float _parryPopAt = float.NegativeInfinity;
        private Vector3 _leftParryFrom;
        private Vector3 _rightParryFrom;
        // PROTOTYPE held plates (B/C): target plate normals for this frame, applied after the pose is placed.
        private CymbalPlates _plates;
        private Camera _camera;
        private Vector3 _leftNormal = Vector3.forward;
        private Vector3 _rightNormal = Vector3.forward;
        private float _rightSpin;
        private float _bobOffset;
        // slash trails: lifetime of the current streak per cymbal, and the extra lifetime earned while hitstop holds the pose.
        private float _leftTrailTime;
        private float _rightTrailTime;
        private float _trailHold;
        private Gradient _trailGradient;
        private static readonly int SpriteRotationId = Shader.PropertyToID("_SpriteRotation");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        private void Awake()
        {
            _player = GetComponent<Player>();
            if (crashWaves == null) crashWaves = GetComponent<CymbalsCrashWaves>();
            if (parryShield == null) parryShield = GetComponent<CymbalsParryShield>();
        }

        private void OnEnable()
        {
            if (tuning == null)
            {
                Debug.LogError("CymbalsWeaponVisual requires a CymbalsTuning asset.", this);
                enabled = false;
                return;
            }
            _trailHold = 0f;
            ApplyTrailSettings(leftTrail, 1f);
            ApplyTrailSettings(rightTrail, 1f);
            _rightProperties ??= new MaterialPropertyBlock();
            // spread players' idle bob apart without touching the shared Random state.
            _bobOffset = Mathf.Repeat(GetInstanceID() * 0.618034f, 1f);
            if (_plates == null && leftCymbal != null && rightCymbal != null)
                _plates = new CymbalPlates(tuning, leftCymbal.transform, rightCymbal.transform);
        }

        // scale lengthens and widens the streak, so heavier hits leave a heavier trail.
        private void ApplyTrailSettings(TrailRenderer trail, float scale)
        {
            if (trail == null) return;
            var weapon = tuning.weapon;
            if (weapon.trailMaterial != null) trail.sharedMaterial = weapon.trailMaterial;
            var time = weapon.trailTime * scale;
            if (trail == leftTrail) _leftTrailTime = time;
            else _rightTrailTime = time;
            trail.time = time + _trailHold;
            trail.startWidth = weapon.trailStartWidth * scale;
            trail.endWidth = weapon.trailEndWidth * scale;
            trail.colorGradient = TrailGradient();
            trail.alignment = LineAlignment.View;
            trail.emitting = false;
        }

        // hot at the cymbal, turning into the class green and fading out along the streak.
        private Gradient TrailGradient()
        {
            var weapon = tuning.weapon;
            var palette = tuning.palette;
            _trailGradient ??= new Gradient();
            _trailGradient.SetKeys(
                new[] { new GradientColorKey(palette.hot, 0f), new GradientColorKey(palette.body, weapon.trailGreenAt) },
                new[] { new GradientAlphaKey(weapon.trailOpacity, 0f), new GradientAlphaKey(0f, 1f) });
            return _trailGradient;
        }

        // trails age on the normal clock, so while this player's hitstop holds the pose their lifetime stretches by
        // the time actually frozen and the streak stays on screen; afterwards the stretch drains away at the same rate.
        private void UpdateTrailHold()
        {
            // the action clock only ticks while the player is enabled, so a disabled player is never treated as frozen.
            var frozen = _player.isActiveAndEnabled ? Mathf.Max(0f, Time.deltaTime - _player.Hitstop.ActionDeltaTime) : 0f;
            _trailHold = frozen > 0f ? _trailHold + frozen : Mathf.Max(0f, _trailHold - Time.deltaTime);
            if (leftTrail != null) leftTrail.time = _leftTrailTime + _trailHold;
            if (rightTrail != null) rightTrail.time = _rightTrailTime + _trailHold;
        }

        public void SetStrikePose(int hitIndex, Vector3 direction, CymbalsAbilities.Phase phase, float progress)
        {
            // a new strike begins its windup from wherever the cymbals are now, so chains and dash-cancels never snap.
            if (!_posing || hitIndex != _hitIndex || phase == CymbalsAbilities.Phase.Windup && _phase != CymbalsAbilities.Phase.Windup)
                _windupCaptured = false;
            _posing = true;
            _hitIndex = hitIndex;
            _direction = direction;
            _phase = phase;
            _progress = progress;
        }

        public override void Cancel()
        {
            _posing = false;
            _windupCaptured = false;
            _crashPosing = false;
            _crashCaptured = false;
        }

        public void SetCrashPose(Vector3 direction, CymbalsAbilities.Phase phase, float progress)
        {
            if (!_crashPosing) _crashCaptured = false;
            _posing = false;
            _crashPosing = true;
            _crashDirection = direction;
            _crashPhase = phase;
            _crashProgress = progress;
        }

        public void SetParryPose(Vector3 direction, float progress)
        {
            if (!_parryPosing)
            {
                _parryCaptured = false;
                if (parryShield != null) parryShield.Begin();
            }
            _posing = false;
            _crashPosing = false;
            _parryPosing = true;
            _parryDirection = direction;
            _parryProgress = Mathf.Clamp01(progress);
            if (parryShield != null) parryShield.SetDirection(direction);
        }

        public void PlayParryPop() => _parryPopAt = Time.time;

        // ripples the shield where something was blocked.
        public void ShowParryBlock(Vector3 point)
        {
            if (parryShield != null) parryShield.Ripple(point);
        }

        public void EndParry()
        {
            _parryPosing = false;
            _parryCaptured = false;
            if (parryShield != null) parryShield.End();
        }

        public void PlayCrashWaves(Vector3 tip, Vector3 direction)
        {
            if (crashWaves != null) crashWaves.Play(tip, direction);
        }

        // the hit area the slam will cover, filling over the windup. It shows only on frames it is called.
        public void ShowCrashPreview(Vector3 tip, Vector3 direction, float progress)
        {
            if (crashWaves != null) crashWaves.ShowPreview(tip, direction, progress);
        }

        public void SetThrowWindup(Vector3 direction, float progress)
        {
            Cancel();
            _throwPose = ThrowPose.Windup;
            _throwDirection = direction;
            _throwWindupProgress = progress;
        }

        // position is owned by CymbalsAbilities; speed is 0..1 and drives the spin; flash marks the apex window.
        public void SetThrownCymbal(Vector3 worldPosition, float normalizedSpeed, bool apexFlash)
        {
            _throwPose = ThrowPose.Flying;
            _thrownPosition = worldPosition;
            _thrownSpeed = normalizedSpeed;
            _apexFlash = apexFlash;
        }

        // recast dash: the remaining cymbal leads at the hitting point.
        public void SetCharge(Vector3 direction)
        {
            _charging = true;
            _chargeDirection = direction;
        }

        public void EndThrow()
        {
            _throwPose = ThrowPose.None;
            _charging = false;
            _apexFlash = false;
            _spinAngle = 0f;
            ApplyRightCymbalProperties(0f, 0f);
        }

        private void LateUpdate()
        {
            if (leftCymbal == null || rightCymbal == null) return;
            UpdateTrailHold();

            // var visible = _player.isActiveAndEnabled && _player.HasActiveInput;
            var visible = CanShowCarriedWeapon(_player);
            var plates = _plates != null && _plates.Active;
            leftCymbal.enabled = visible && !plates;
            rightCymbal.enabled = visible && !plates;
            if (!visible)
            {
                _placed = false;
                SetTrail(leftTrail, false);
                SetTrail(rightTrail, false);
                _plates?.Hide();
                return;
            }
            _rightSpin = 0f;

            if (_throwPose != ThrowPose.None)
            {
                PlaceThrowPose();
                _placed = true;
                ApplyPlates();
                return;
            }

            if (_crashPosing)
            {
                PlaceCrashPose();
                _placed = true;
                ApplyPlates();
                return;
            }

            if (_parryPosing)
            {
                PlaceParryPose();
                _placed = true;
                ApplyPlates();
                return;
            }

            var hits = tuning.combo.hits;
            var posing = _posing && hits != null && _hitIndex >= 0 && _hitIndex < hits.Length;
            var guardDirection = posing ? _direction : _player.Movement.FacingDirection;
            var follow = !_placed ? 1f : 1f - Mathf.Exp(-tuning.weapon.followSharpness * Time.deltaTime);

            var hit = posing ? hits[_hitIndex] : default;
            var bothSwing = posing && hit.left.swings && hit.right.swings;
            if (posing && _phase == CymbalsAbilities.Phase.Windup && !_windupCaptured)
            {
                _leftWindupFrom = leftCymbal.transform.position - transform.position;
                _rightWindupFrom = rightCymbal.transform.position - transform.position;
                _windupCaptured = true;
            }

            PlaceCymbal(leftCymbal, -1f, posing && hit.left.swings, hit.left, bothSwing, hit.plateFacing, guardDirection, _leftWindupFrom, follow);
            PlaceCymbal(rightCymbal, 1f, posing && hit.right.swings, hit.right, bothSwing, hit.plateFacing, guardDirection, _rightWindupFrom, follow);

            // the streak only draws while a cymbal sweeps through the hitting point.
            var sweeping = posing && (_phase == CymbalsAbilities.Phase.Approach || _phase == CymbalsAbilities.Phase.FollowThrough);
            SetTrail(leftTrail, sweeping && hit.left.swings, hit.trailScale);
            SetTrail(rightTrail, sweeping && hit.right.swings, hit.trailScale);
            _placed = true;
            ApplyPlates();
        }

        private void ApplyPlates()
        {
            if (_plates == null) return;
            if (!_plates.Active)
            {
                _plates.Hide();
                return;
            }
            if (_camera == null) _camera = Camera.main;
            var view = _camera != null ? _camera.transform.forward : Vector3.forward;
            // the plates turn on the player's action clock, so hitstop holds them still like the rest of the pose.
            _plates.Apply(_leftNormal, _rightNormal, _rightSpin, _player.Movement.FacingDirection, transform.position, view,
                _player.Hitstop.ActionDeltaTime);
        }

        // guard position: the original floating ring, or in the hands when a held-plate style is on.
        private Vector3 Guard(Vector3 facing, float side, bool bob = true)
        {
            var weapon = tuning.weapon;
            var plates = tuning.plates;
            if (plates.style == CymbalsTuning.PlateStyle.FloatingSprite)
                return Offset(facing, side * weapon.restAngle, weapon.restDistance, weapon.restHeight, 0f);
            var sideways = Vector3.Cross(Vector3.up, facing).normalized;
            var height = plates.holdHeight + (bob ? Bob() : 0f);
            return sideways * (side * plates.holdSide) + facing.normalized * plates.holdForward + Vector3.up * height;
        }

        // presentation-only idle bob of the held plates, offset per player so a group does not bob in step.
        private float Bob()
        {
            var plates = tuning.plates;
            if (plates.bobHeight <= 0f || plates.bobSpeed <= 0f) return 0f;
            return Mathf.Sin((Time.time * plates.bobSpeed + _bobOffset) * Mathf.PI * 2f) * plates.bobHeight;
        }

        // held plates face outward and forward, tipped up a little, and never edge-on to the camera.
        private Vector3 HoldNormal(Vector3 facing, float side)
        {
            var plates = tuning.plates;
            // 0 degrees aims the face at the head; it turns toward the facing direction as the angle grows to 90.
            var toHead = (Vector3.up * plates.headHeight - Guard(facing, side, false)).normalized;
            var forward = Vector3.ProjectOnPlane(facing, toHead).normalized;
            var angle = plates.holdHeadAngle * Mathf.Deg2Rad;
            return Biased(toHead * Mathf.Cos(angle) + forward * Mathf.Sin(angle));
        }

        private Vector3 Biased(Vector3 normal)
        {
            if (_camera == null) _camera = Camera.main;
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.forward;
            normal.Normalize();
            if (_camera == null) return normal;
            // keep at least a minimum share of the face toward or away from the camera; a back stays a back.
            var view = -_camera.transform.forward;
            var facing = Vector3.Dot(normal, view);
            var minimum = tuning.plates.minimumCameraFacing;
            if (Mathf.Abs(facing) >= minimum) return normal;
            var across = normal - view * facing;
            if (across.sqrMagnitude < 1e-6f) return view;
            return (across.normalized * Mathf.Sqrt(1f - minimum * minimum) + view * (facing >= 0f ? minimum : -minimum)).normalized;
        }

        private Vector3 TowardCamera()
        {
            if (_camera == null) _camera = Camera.main;
            return _camera != null ? -_camera.transform.forward : Vector3.back;
        }

        private void SetNormal(float side, Vector3 normal)
        {
            if (side < 0f) _leftNormal = normal;
            else _rightNormal = normal;
        }

        private void PlaceCymbal(SpriteRenderer cymbal, float side, bool swinging, CymbalsTuning.HandMotion motion,
            bool bothSwing, CymbalsTuning.PlateFacing plateFacing, Vector3 guardDirection, Vector3 windupFrom, float follow)
        {
            var weapon = tuning.weapon;
            var guard = Guard(guardDirection, side);
            var scale = weapon.spriteScale;
            var hold = HoldNormal(guardDirection, side);

            if (!swinging)
            {
                SetNormal(side, hold);
                // idle and non-swinging hands drift to their guard pose.
                cymbal.transform.position = Vector3.Lerp(cymbal.transform.position, transform.position + guard, follow);
                cymbal.transform.localScale = Vector3.one * scale;
                return;
            }

            // swinging hands are placed exactly, with no smoothing, so the hitting point is met on time.
            var combo = tuning.combo;
            var spacing = bothSwing ? side * weapon.clashSpacing * 0.5f : 0f;
            var start = Offset(_direction, motion.startPose.x, motion.startPose.y, combo.hitHeight, spacing);
            var hitPoint = Offset(_direction, 0f, combo.hitDistance, combo.hitHeight, spacing);
            var end = Offset(_direction, motion.endPose.x, motion.endPose.y, combo.hitHeight, spacing);
            Vector3 offset;
            switch (_phase)
            {
                case CymbalsAbilities.Phase.Windup:
                    offset = Vector3.LerpUnclamped(windupFrom, start, weapon.windupEasing.Evaluate(_progress));
                    break;
                case CymbalsAbilities.Phase.Approach:
                    offset = Sweep(motion.startPose, new Vector2(0f, combo.hitDistance), weapon.approachEasing.Evaluate(_progress), spacing);
                    break;
                case CymbalsAbilities.Phase.FollowThrough:
                    offset = Sweep(new Vector2(0f, combo.hitDistance), motion.endPose, weapon.followThroughEasing.Evaluate(_progress), spacing);
                    scale *= Mathf.Lerp(weapon.impactScale, 1f, _progress);
                    break;
                default:
                    offset = Vector3.LerpUnclamped(end, guard, weapon.recoveryEasing.Evaluate(_progress));
                    break;
            }

            // circle: a slashing disc facing the camera; clash: upright, face to face; shield: face toward the aim.
            var strike = plateFacing switch
            {
                CymbalsTuning.PlateFacing.Clash => Biased(Vector3.Cross(Vector3.up, _direction) * -side),
                CymbalsTuning.PlateFacing.Shield => Biased(_direction),
                _ => TowardCamera()
            };
            SetNormal(side, _phase switch
            {
                CymbalsAbilities.Phase.Windup => Vector3.Slerp(hold, strike, weapon.windupEasing.Evaluate(_progress)),
                CymbalsAbilities.Phase.Recovery => Vector3.Slerp(strike, hold, weapon.recoveryEasing.Evaluate(_progress)),
                _ => strike
            });

            // keep the endpoints exact regardless of how the easing curves are authored.
            if (_phase == CymbalsAbilities.Phase.Approach && _progress >= 1f
                || _phase == CymbalsAbilities.Phase.FollowThrough && _progress <= 0f) offset = hitPoint;

            cymbal.transform.position = transform.position + offset;
            cymbal.transform.localScale = Vector3.one * scale;
        }

        private void PlaceThrowPose()
        {
            var weapon = tuning.weapon;
            var throwSettings = tuning.cymbalThrow;
            var combo = tuning.combo;
            var follow = 1f - Mathf.Exp(-weapon.followSharpness * Time.deltaTime);

            // left hand: guard, or leading at the hitting point during the recast dash.
            if (_charging)
            {
                leftCymbal.transform.position = transform.position + Offset(_chargeDirection, 0f, combo.hitDistance, combo.hitHeight, 0f);
                leftCymbal.transform.localScale = Vector3.one * weapon.spriteScale * weapon.impactScale;
                _leftNormal = Biased(_chargeDirection);
                SetTrail(leftTrail, true);
            }
            else
            {
                var guard = Guard(_player.Movement.FacingDirection, -1f);
                leftCymbal.transform.position = Vector3.Lerp(leftCymbal.transform.position, transform.position + guard, follow);
                _leftNormal = HoldNormal(_player.Movement.FacingDirection, -1f);
                leftCymbal.transform.localScale = Vector3.one * weapon.spriteScale;
                SetTrail(leftTrail, false);
            }

            var scale = weapon.spriteScale;
            if (_throwPose == ThrowPose.Windup)
            {
                // pull the right cymbal back behind the throwing shoulder.
                var from = Guard(_throwDirection, 1f);
                _rightNormal = HoldNormal(_throwDirection, 1f);
                var back = Offset(_throwDirection, 140f, weapon.restDistance + 0.15f, combo.hitHeight, 0f);
                rightCymbal.transform.position = transform.position + Vector3.LerpUnclamped(from, back, weapon.windupEasing.Evaluate(_throwWindupProgress));
                rightCymbal.transform.localScale = Vector3.one * scale;
                SetTrail(rightTrail, false);
                ApplyRightCymbalProperties(0f, 0f);
                return;
            }

            // flying: exact gameplay position; spin follows travel speed, so it visibly slows at the apex.
            _spinAngle = Mathf.Repeat(_spinAngle + throwSettings.spinSpeed * Mathf.Lerp(throwSettings.minimumSpin, 1f, _thrownSpeed) * Time.deltaTime, 360f);
            var flash = 0f;
            if (_apexFlash)
            {
                flash = throwSettings.recastFlashAmount * (0.5f + 0.5f * Mathf.Sin(Time.time * throwSettings.recastFlashRate * Mathf.PI * 2f));
                scale *= 1.15f;
            }
            rightCymbal.transform.position = _thrownPosition;
            // a thrown cymbal flies flat, spinning about its own axis.
            _rightNormal = Vector3.up;
            _rightSpin = _spinAngle;
            rightCymbal.transform.localScale = Vector3.one * scale;
            SetTrail(rightTrail, true);
            ApplyRightCymbalProperties(_spinAngle, flash);
        }

        private void PlaceCrashPose()
        {
            var weapon = tuning.weapon;
            var combo = tuning.combo;
            var crash = tuning.crash;
            if (!_crashCaptured)
            {
                _leftCrashFrom = leftCymbal.transform.position - transform.position;
                _rightCrashFrom = rightCymbal.transform.position - transform.position;
                _crashCaptured = true;
            }

            var side = Vector3.Cross(Vector3.up, _crashDirection);
            var overhead = Vector3.up * (weapon.restHeight + crash.windupRaise) - _crashDirection * crash.windupPullBack;
            var hit = Offset(_crashDirection, 0f, combo.hitDistance, combo.hitHeight, 0f);
            var spacing = side * (weapon.clashSpacing * 0.5f);
            var scale = weapon.spriteScale;
            Vector3 left, right;
            switch (_crashPhase)
            {
                case CymbalsAbilities.Phase.Windup:
                {
                    // raise both cymbals overhead, pulled back and wide apart like an opening jaw, from wherever they were.
                    var t = weapon.windupEasing.Evaluate(_crashProgress);
                    left = Vector3.LerpUnclamped(_leftCrashFrom, overhead - side * crash.windupSpread, t);
                    right = Vector3.LerpUnclamped(_rightCrashFrom, overhead + side * crash.windupSpread, t);
                    _leftNormal = Vector3.Slerp(HoldNormal(_crashDirection, -1f), Biased(side), t);
                    _rightNormal = Vector3.Slerp(HoldNormal(_crashDirection, 1f), Biased(-side), t);
                    break;
                }
                case CymbalsAbilities.Phase.Recovery:
                {
                    var t = weapon.recoveryEasing.Evaluate(_crashProgress);
                    left = Vector3.LerpUnclamped(hit - spacing, Guard(_crashDirection, -1f), t);
                    right = Vector3.LerpUnclamped(hit + spacing, Guard(_crashDirection, 1f), t);
                    _leftNormal = Vector3.Slerp(Biased(side), HoldNormal(_crashDirection, -1f), t);
                    _rightNormal = Vector3.Slerp(Biased(-side), HoldNormal(_crashDirection, 1f), t);
                    break;
                }
                default:
                    // the slam: both cymbals meet exactly on the hitting point, where the triangle starts.
                    left = hit - spacing;
                    right = hit + spacing;
                    _leftNormal = Biased(side);
                    _rightNormal = Biased(-side);
                    scale *= Mathf.Lerp(weapon.impactScale * 1.2f, weapon.impactScale, _crashProgress);
                    break;
            }

            leftCymbal.transform.position = transform.position + left;
            rightCymbal.transform.position = transform.position + right;
            leftCymbal.transform.localScale = Vector3.one * scale;
            rightCymbal.transform.localScale = Vector3.one * scale;
            SetTrail(leftTrail, false);
            SetTrail(rightTrail, false);
        }

        private void PlaceParryPose()
        {
            var weapon = tuning.weapon;
            var combo = tuning.combo;
            var parry = tuning.parry;
            if (!_parryCaptured)
            {
                _leftParryFrom = leftCymbal.transform.position - transform.position;
                _rightParryFrom = rightCymbal.transform.position - transform.position;
                _parryCaptured = true;
            }

            // held side by side at the hitting point, spread apart to cover the cone, turning with the aim.
            var sideAxis = Vector3.Cross(Vector3.up, _parryDirection);
            var side = sideAxis * (parry.cymbalSpread * 0.5f);
            var hit = Offset(_parryDirection, 0f, combo.hitDistance, combo.hitHeight, 0f);
            var t = weapon.windupEasing.Evaluate(_parryProgress);
            var left = Vector3.LerpUnclamped(_leftParryFrom, hit - side + Shake(sideAxis, 0f), t);
            var right = Vector3.LerpUnclamped(_rightParryFrom, hit + side + Shake(sideAxis, 7.3f), t);

            var scale = weapon.spriteScale;
            _leftNormal = _rightNormal = Biased(_parryDirection);
            var pop = (Time.time - _parryPopAt) / parry.parryPopTime;
            if (pop >= 0f && pop < 1f) scale *= Mathf.Lerp(parry.parryPopScale, 1f, pop);

            leftCymbal.transform.position = transform.position + left;
            rightCymbal.transform.position = transform.position + right;
            leftCymbal.transform.localScale = Vector3.one * scale;
            rightCymbal.transform.localScale = Vector3.one * scale;
            SetTrail(leftTrail, false);
            SetTrail(rightTrail, false);
        }

        // a small trembling offset in the screen-facing plane; each cymbal uses its own noise lane.
        private Vector3 Shake(Vector3 sideAxis, float lane)
        {
            var parry = tuning.parry;
            if (parry.shakeAmplitude <= 0f) return Vector3.zero;
            var time = Time.time * parry.shakeFrequency;
            var x = Mathf.PerlinNoise(time, lane) * 2f - 1f;
            var y = Mathf.PerlinNoise(lane + 3.1f, time) * 2f - 1f;
            return (sideAxis * x + Vector3.up * y) * parry.shakeAmplitude;
        }

        private void ApplyRightCymbalProperties(float rotation, float flash)
        {
            if (rightCymbal == null || _rightProperties == null) return;
            rightCymbal.GetPropertyBlock(_rightProperties);
            _rightProperties.SetFloat(SpriteRotationId, rotation);
            _rightProperties.SetFloat(FlashAmountId, flash);
            _rightProperties.SetColor(FlashColorId, tuning.cymbalThrow.recastFlashColor);
            rightCymbal.SetPropertyBlock(_rightProperties);
        }

        private void SetTrail(TrailRenderer trail, bool emitting, float scale = 1f)
        {
            if (trail == null || trail.emitting == emitting) return;
            // starting a new streak clears the last one so it never connects through the guard pose.
            if (emitting)
            {
                ApplyTrailSettings(trail, scale);
                trail.Clear();
            }
            trail.emitting = emitting;
        }

        // sweeps around the player (angle and distance interpolate separately), so slashes travel in an arc.
        private Vector3 Sweep(Vector2 from, Vector2 to, float t, float spacing) =>
            Offset(_direction, Mathf.LerpUnclamped(from.x, to.x, t), Mathf.LerpUnclamped(from.y, to.y, t), tuning.combo.hitHeight, spacing);

        private static Vector3 Offset(Vector3 aim, float angle, float distance, float height, float sideways)
        {
            var right = Vector3.Cross(Vector3.up, aim);
            return Quaternion.AngleAxis(angle, Vector3.up) * aim * distance + right * sideways + Vector3.up * height;
        }

        private void OnDisable()
        {
            Cancel();
            EndThrow();
            EndParry();
            if (leftCymbal != null) leftCymbal.enabled = false;
            if (rightCymbal != null) rightCymbal.enabled = false;
            SetTrail(leftTrail, false);
            SetTrail(rightTrail, false);
        }
    }
}
