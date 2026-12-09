namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class KunaiRecallAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private const int AnticipationFrames = 6;
        private const int FinishFrames = 7;
        private const float FinishFrameRate = 12f;

        [SerializeField] private Material lightningMaterial;

        private sealed class Anchor
        {
            internal ElectricKnifeProjectile Knife;
            internal Vector3 Origin;
            internal BossWarningRing Circle;
            internal LineRenderer Lane;
            internal readonly HashSet<Player> HitPlayers = new(4);
        }

        private readonly List<Anchor> _anchors = new(ElectricKnivesAttack.KnivesPerCast);
        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private MaterialPropertyBlock _warningProperties;
        private Vector3 _destination;
        private float _explosionRadius, _returnRadius, _returnSpeed;
        private float _releasedAt;
        private bool _running, _released, _controlReleased;
        private int _pose = -1;

        internal bool IsExpiry { get; private set; }
        public override bool CanStart => _owner && _owner.CanResolveKnifeBatch && _anchors.Count > 0;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        internal override bool CanReserve(BaseBoss owner) =>
            owner is Boss3Controller { CanResolveKnifeBatch: true, KnifeBatchExpired: false };

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _owner = owner as Boss3Controller;
            if (!_owner || !_owner.CanResolveKnifeBatch || !_owner.HasArena || !lightningMaterial) return;

            _tuning = _owner.Tuning;
            IsExpiry = _owner.KnifeBatchExpired;
            _explosionRadius = _tuning.knifeOverloadRadius;
            _returnRadius = _tuning.knifeRecallRadius;
            _returnSpeed = Mathf.Max(0.1f, _tuning.knifeRecallSpeed);
            _destination = _owner.Movement.Position;
            _destination.y = _owner.ArenaGroundY + 0.05f;

            var longestFlight = 0f;
            foreach (var knife in _owner.Knives)
            {
                if (!knife || !knife.isActiveAndEnabled || !knife.IsEmbedded) continue;
                var origin = knife.transform.position;
                origin.y = _destination.y;
                _anchors.Add(new Anchor { Knife = knife, Origin = origin });
                longestFlight = Mathf.Max(longestFlight, Vector3.Distance(origin, _destination));
            }
            windUpTime = IsExpiry ? _tuning.knifeExpiryWarningDuration : _tuning.knifeRecallWarningDuration;
            activeTime = IsExpiry ? 0f : Mathf.Max(longestFlight / _returnSpeed, FinishFrames / FinishFrameRate);
        }

        public override void Attack()
        {
            if (!CanStart || !_owner.BeginKnifeResolution()) return;
            _running = true;
            _owner.AttackAudio?.StartTracking(this, recall: true);
            startTime = Time.time;
            _owner.Movement.StopMovement();
            _warningProperties = new MaterialPropertyBlock();
            _warningProperties.SetFloat(TelegraphId, 1f);
            foreach (var anchor in _anchors)
            {
                anchor.Circle = BossWarningRing.Create("Kunai Overload Warning", transform, lightningMaterial, _explosionRadius, 1);
                anchor.Circle.transform.position = anchor.Origin + Vector3.up * 0.035f;
                if (IsExpiry) continue;

                var lane = new GameObject("Kunai Recall Lane") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                lane.transform.SetParent(transform, false);
                lane.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                anchor.Lane = lane.AddComponent<LineRenderer>();
                anchor.Lane.alignment = LineAlignment.TransformZ;
                anchor.Lane.sharedMaterial = lightningMaterial;
                anchor.Lane.shadowCastingMode = ShadowCastingMode.Off;
                anchor.Lane.receiveShadows = false;
                anchor.Lane.positionCount = 2;
                anchor.Lane.numCapVertices = 4;
                anchor.Lane.widthMultiplier = _returnRadius * 2f;
                var elevation = Vector3.up * 0.025f;
                anchor.Lane.SetPosition(0, anchor.Origin + elevation);
                anchor.Lane.SetPosition(1, _destination + elevation);
            }
            Update();
        }

        private void Update()
        {
            if (!_running || _controlReleased) return;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _owner.IsCastInterrupted)
            {
                Cancel();
                return;
            }

            if (!_released)
            {
                var elapsed = Time.time - startTime;
                if (elapsed < windUpTime)
                {
                    if (!IsExpiry)
                        SetPose(Mathf.Min(AnticipationFrames - 1, Mathf.FloorToInt(elapsed / windUpTime * AnticipationFrames)));
                    var pulse = _tuning.GetWarningPulseColor(elapsed);
                    _warningProperties.SetVector(TelegraphColorId, pulse);
                    foreach (var anchor in _anchors)
                    {
                        anchor.Circle.SetColor(pulse);
                        if (anchor.Lane) anchor.Lane.SetPropertyBlock(_warningProperties);
                    }
                    return;
                }
                Release();
            }

            if (!_running) return;
            var recoveryElapsed = Time.time - _releasedAt;
            if (!IsExpiry)
                SetPose(AnticipationFrames + Mathf.Min(FinishFrames - 1, Mathf.FloorToInt(recoveryElapsed * FinishFrameRate)));
            if (_owner.Knives.Count == 0 && (IsExpiry || recoveryElapsed >= FinishFrames / FinishFrameRate))
            {
                _controlReleased = true;
                NotifyBossControlReleased();
            }
        }

        private void Release()
        {
            _released = true;
            _owner.AttackAudio?.StopTracking(this);
            _releasedAt = Time.time;
            if (!IsExpiry) SetPose(AnticipationFrames); // GroundpoundEnd_00 happens at the release.
            foreach (var anchor in _anchors)
            {
                anchor.Circle.SetVisible(false);
                if (anchor.Lane) anchor.Lane.enabled = false;
                if (!IsExpiry && anchor.Knife)
                {
                    anchor.Knife.BeginRecall(_destination);
                    _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.recallReturn);
                }
            }

            foreach (var anchor in _anchors)
            {
                if (!_running) return;
                if (!anchor.Knife || !anchor.Knife.isActiveAndEnabled) continue;
                _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.overload);
                _owner.PlayElectricalImpact(anchor.Origin, lightningMaterial, _tuning.knifeOverloadImpact, _explosionRadius);
                DamageAlong(anchor.Origin, anchor.Origin, _explosionRadius, _tuning.knifeOverloadDamage);
                if (IsExpiry && _running) _owner.ReturnKnife(anchor.Knife);
            }
        }

        private void FixedUpdate()
        {
            if (!_running || !_released || IsExpiry || _controlReleased) return;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _owner.IsCastInterrupted)
            {
                Cancel();
                return;
            }

            foreach (var anchor in _anchors)
            {
                if (!_running) return;
                var knife = anchor.Knife;
                if (!knife || !knife.isActiveAndEnabled) continue;
                var from = knife.transform.position;
                var next = Vector3.MoveTowards(from, _destination, _returnSpeed * Time.fixedDeltaTime);
                knife.transform.position = next;
                DamageAlong(from, next, _returnRadius, _tuning.knifeRecallDamage, anchor.HitPlayers);
                if (_running && next == _destination) _owner.ReturnKnife(knife);
            }
        }

        private void DamageAlong(Vector3 from, Vector3 to, float radius, int damage, HashSet<Player> hitPlayers = null)
        {
            var segment = to - from;
            var squaredLength = segment.sqrMagnitude;
            var targets = _owner.Targets;
            for (var i = targets.Count - 1; i >= 0 && _running; i--)
            {
                if (i >= targets.Count) continue;
                var player = targets[i];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable || hitPlayers?.Contains(player) == true) continue;
                // a returning knife passes through a parry shield, harmless to that player for the rest of its flight.
                if (hitPlayers != null && player.Abilities && player.Abilities.TryGetParryShield(out var shield)
                    && shield.TryIntersect(from, to, radius, out _, out var parryPoint))
                {
                    hitPlayers.Add(player);
                    player.Abilities.ParryAt(parryPoint);
                    continue;
                }

                player.Hurtbox.GetWorldCapsule(out var feet, out _, out var playerRadius);
                feet.y = from.y;
                var fraction = squaredLength > 0f ? Mathf.Clamp01(Vector3.Dot(feet - from, segment) / squaredLength) : 0f;
                var incoming = from + segment * fraction - feet;
                var reach = radius + playerRadius;
                if (incoming.sqrMagnitude > reach * reach) continue;
                var direction = incoming.sqrMagnitude > 0.0001f ? incoming.normalized : -segment.normalized;
                if (player.Health.TryTakeDamage(damage, direction, _owner)) hitPlayers?.Add(player);
            }
        }

        private void SetPose(int pose)
        {
            if (_pose == pose) return;
            _pose = pose;
            _owner.SetKnifeRecallPose(pose);
        }

        public override void Cancel()
        {
            if (_owner) _owner.AttackAudio?.StopTracking(this);
            if (!_running) return;
            _running = false;
            foreach (var anchor in _anchors)
            {
                if (anchor.Circle) anchor.Circle.SetVisible(false);
                if (anchor.Lane) anchor.Lane.enabled = false;
            }
            if (_owner)
            {
                if (!IsExpiry) SetPose(-1);
                _owner.ClearKnives();
            }
            if (!_controlReleased) NotifyBossControlReleased();
        }
    }
}
