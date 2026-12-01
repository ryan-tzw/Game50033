namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class ChainArcAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");

        [SerializeField] private Material lightningMaterial;

        private struct Link
        {
            public ElectricKnifeProjectile Knife;
            public float DistanceSquared;
            public LineRenderer Line;
            public BossWarningRing Marker;
        }

        private readonly List<Link> _links = new(4);
        private readonly HashSet<Player> _contacted = new(4);
        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private MaterialPropertyBlock _properties;
        private bool _running;

        public override bool CanStart => _links.Count > 0;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        internal override bool CanReserve(BaseBoss owner)
        {
            if (owner is not Boss3Controller bot || bot.Attacks.CurrentPhase != 2) return false;
            foreach (var knife in bot.Knives)
            {
                if (knife && knife.isActiveAndEnabled && knife.IsEmbedded) return true;
            }
            return false;
        }

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            if (owner is not Boss3Controller bot || bot.Attacks.CurrentPhase != 2
                || !bot.HasArena || !bot.Tuning || !lightningMaterial) return;
            _owner = bot;
            _tuning = bot.Tuning;
            windUpTime = _tuning.chainTelegraphDuration;
            activeTime = _tuning.chainActiveDuration;
            recoveryTime = _tuning.chainRecoveryDuration;
            var origin = bot.Movement.Position;
            var linkCount = _tuning.chainLinkCount;

            foreach (var knife in bot.Knives)
            {
                if (!knife || !knife.isActiveAndEnabled || !knife.IsEmbedded) continue;
                var offset = knife.transform.position - origin;
                offset.y = 0f;
                var distance = offset.sqrMagnitude;
                if (distance <= 0.0001f) continue;

                var index = _links.Count;
                while (index > 0 && distance < _links[index - 1].DistanceSquared) index--;
                if (index >= linkCount) continue;
                if (_links.Count == linkCount) _links.RemoveAt(linkCount - 1);
                _links.Insert(index, new Link { Knife = knife, DistanceSquared = distance });
            }
        }

        public override void Attack()
        {
            _running = true;
            startTime = Time.time;
            _properties = new MaterialPropertyBlock();
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                var arc = new GameObject("Chain Arc Link") { layer = layer };
                arc.transform.SetParent(transform, false);
                arc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                link.Line = arc.AddComponent<LineRenderer>();
                link.Line.sharedMaterial = lightningMaterial;
                link.Line.alignment = LineAlignment.TransformZ;
                link.Line.shadowCastingMode = ShadowCastingMode.Off;
                link.Line.receiveShadows = false;
                link.Line.positionCount = 2;
                link.Line.numCapVertices = 4;
                link.Line.widthMultiplier = _tuning.chainWidth;
                link.Marker = BossWarningRing.Create("Chain Arc Anchor", transform, lightningMaterial, 0.28f, sortingOrder: 1);
                _links[i] = link;
            }
            Update();
        }

        private void Update()
        {
            if (!_running) return;
            var elapsed = Time.time - startTime;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || elapsed >= windUpTime + activeTime)
            {
                Cancel();
                return;
            }

            var warning = elapsed < windUpTime;
            var pulse = _tuning.GetWarningPulseColor(elapsed);
            _properties.SetFloat(TelegraphId, warning ? 1f : 0f);
            _properties.SetVector(TelegraphColorId, pulse);
            var origin = _owner.Movement.Position;
            origin.y = _owner.ArenaGroundY + 0.10f;
            var connected = false;
            for (var linkIndex = 0; linkIndex < _links.Count; linkIndex++)
            {
                var link = _links[linkIndex];
                if (!link.Line.enabled) continue;
                if (!link.Knife || !link.Knife.isActiveAndEnabled || !link.Knife.IsEmbedded)
                {
                    link.Line.enabled = false;
                    link.Marker.SetVisible(false);
                    continue;
                }

                connected = true;
                var endpoint = link.Knife.transform.position;
                endpoint.y = origin.y;
                link.Line.SetPosition(0, origin);
                link.Line.SetPosition(1, endpoint);
                link.Line.SetPropertyBlock(_properties);
                link.Marker.SetVisible(warning);
                if (warning)
                {
                    link.Marker.transform.position = endpoint + Vector3.up * 0.015f;
                    link.Marker.SetColor(pulse);
                    continue;
                }

                var segment = endpoint - origin;
                var lengthSquared = segment.sqrMagnitude;
                var targets = _owner.Targets;
                // damage may remove a downed player from the roster during this loop.
                for (var i = targets.Count - 1; i >= 0 && _running; i--)
                {
                    if (i >= targets.Count) continue;
                    var player = targets[i];
                    if (!player || _contacted.Contains(player) || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                    player.Hurtbox.GetWorldCapsule(out var feet, out _, out var radius);
                    feet.y = origin.y;
                    var along = lengthSquared > 0f ? Mathf.Clamp01(Vector3.Dot(feet - origin, segment) / lengthSquared) : 0f;
                    var toContact = origin + segment * along - feet;
                    var reach = link.Line.widthMultiplier * 0.5f + radius;
                    if (toContact.sqrMagnitude > reach * reach) continue;

                    _contacted.Add(player);
                    var incoming = toContact.sqrMagnitude > 0.0001f ? toContact.normalized : (origin - feet).normalized;
                    player.Health.TryTakeDamage(_tuning.chainDamage, incoming, _owner);
                }
                if (!_running) return;
            }

            if (!connected) Cancel();
        }

        public override void Cancel()
        {
            if (!_running) return;
            _running = false;
            foreach (var link in _links)
            {
                link.Line.enabled = false;
                link.Marker.SetVisible(false);
            }
            NotifyBossControlReleased();
        }
    }
}
