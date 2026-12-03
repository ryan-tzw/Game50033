namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class Boss3TetherNetwork : MonoBehaviour
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");

        [SerializeField] private Material lightningMaterial;

        private enum Stage { Tracking, Flight, Grounded }

        private struct Link
        {
            public Transform LandingMarker;
            public ElectricKnifeProjectile Knife;
            public LineRenderer Line;
            public BossWarningRing Marker;
            public float DistanceSquared;
        }

        private readonly List<Link> _links = new(4);
        private HashSet<Player> _previousContacts = new(4);
        private HashSet<Player> _contacts = new(4);
        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private Transform _throwVisual;
        private MaterialPropertyBlock _properties;
        private Vector3 _previousOrigin;
        private float _warningStartedAt;
        private bool _wasDamaging;
        private Stage _stage;

        internal bool HasGroundedLinks => _stage == Stage.Grounded && _links.Count > 0;
        internal bool HasActiveLinks => _wasDamaging && HasGroundedLinks;

        internal void CopyActiveAnchorsTo(List<ElectricKnifeProjectile> anchors)
        {
            if (!HasActiveLinks) return;
            foreach (var link in _links)
                if (link.Knife && link.Knife.isActiveAndEnabled && link.Knife.IsEmbedded)
                    anchors.Add(link.Knife);
        }

        internal bool IsActiveAnchor(ElectricKnifeProjectile knife)
        {
            if (!HasActiveLinks || !knife || !knife.isActiveAndEnabled || !knife.IsEmbedded) return false;
            foreach (var link in _links)
                if (link.Knife == knife) return true;
            return false;
        }

        internal void SurgeAnchor(ElectricKnifeProjectile knife)
        {
            if (IsActiveAnchor(knife)) knife.SurgeField();
        }

        internal void Begin(Boss3Controller owner, IReadOnlyList<MeshRenderer> markers, Transform throwVisual)
        {
            _owner = owner;
            _tuning = owner.Tuning;
            _throwVisual = throwVisual;
            var origin = GroundOrigin();
            var linkCount = _tuning.chainLinkCount;
            if (!lightningMaterial || linkCount <= 0) return;

            // Choose the links once so their identities stay readable while the warnings move.
            foreach (var marker in markers)
            {
                if (!marker) continue;
                var offset = marker.transform.position - origin;
                offset.y = 0f;
                var distance = offset.sqrMagnitude;
                var index = _links.Count;
                while (index > 0 && distance < _links[index - 1].DistanceSquared) index--;
                if (index >= linkCount) continue;
                if (_links.Count == linkCount) _links.RemoveAt(linkCount - 1);
                _links.Insert(index, new Link { LandingMarker = marker.transform, DistanceSquared = distance });
            }

            _properties = new MaterialPropertyBlock();
            _warningStartedAt = Time.time;
            _previousOrigin = origin;
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                var arc = new GameObject("Kunai Tether") { layer = layer };
                arc.transform.SetParent(transform, false);
                arc.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                link.Line = arc.AddComponent<LineRenderer>();
                link.Line.sharedMaterial = lightningMaterial;
                link.Line.alignment = LineAlignment.TransformZ;
                link.Line.shadowCastingMode = ShadowCastingMode.Off;
                link.Line.receiveShadows = false;
                link.Line.positionCount = 2;
                link.Line.numCapVertices = 4;
                link.Line.widthMultiplier = _tuning.chainWidth;
                link.Marker = BossWarningRing.Create("Kunai Tether Anchor", transform, lightningMaterial, 0.28f, sortingOrder: 1);
                link.Marker.SetVisible(false);
                _links[i] = link;
            }
            LateUpdate();
        }

        internal void AttachKnife(Transform landingMarker, ElectricKnifeProjectile knife)
        {
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                if (link.LandingMarker != landingMarker) continue;
                link.Knife = knife;
                _links[i] = link;
                _stage = Stage.Flight;
                return;
            }
        }

        internal void BeginGroundWarning()
        {
            _stage = Stage.Grounded;
            _warningStartedAt = Time.time;
            _previousOrigin = GroundOrigin();
        }

        private void LateUpdate()
        {
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _links.Count == 0)
            {
                if (_owner) _owner.AttackAudio?.StopTether(this);
                return;
            }

            var origin = GroundOrigin();
            var visualOrigin = origin;
            var cast = _owner.ActiveElectricKnives;
            if (_stage != Stage.Tracking && cast && _throwVisual)
            {
                // the fall animation owns the hand-to-feet transition even if the knives land first.
                var hand = _throwVisual.position + Vector3.up * ElectricKnifeProjectile.ThrowHandHeight;
                visualOrigin = Vector3.Lerp(hand, origin, cast.FallProgress);
            }
            var elapsed = Time.time - _warningStartedAt;
            var groundWarning = _stage == Stage.Grounded && elapsed < _tuning.chainTelegraphDuration;
            var pulse = _tuning.GetWarningPulseColor(elapsed);
            _properties.SetFloat(TelegraphId, _stage == Stage.Tracking ? 1f : 0f);
            _properties.SetVector(TelegraphColorId, pulse);
            for (var i = _links.Count - 1; i >= 0; i--)
            {
                var link = _links[i];
                var valid = _stage == Stage.Tracking ? link.LandingMarker
                    : link.Knife && link.Knife.isActiveAndEnabled && (_stage == Stage.Flight || link.Knife.IsEmbedded);
                if (!valid)
                {
                    link.Line.gameObject.SetActive(false);
                    link.Marker.SetVisible(false);
                    if (link.Knife) link.Knife.SetConducting(false);
                    _links.RemoveAt(i);
                    continue;
                }

                var endpoint = _stage switch
                {
                    Stage.Tracking => link.LandingMarker.position,
                    Stage.Flight => link.Knife.TetherPoint,
                    _ => link.Knife.transform.position
                };
                if (_stage != Stage.Flight) endpoint.y = origin.y;
                link.Line.SetPosition(0, visualOrigin);
                link.Line.SetPosition(1, endpoint);
                link.Line.SetPropertyBlock(_properties);
                link.Marker.SetVisible(groundWarning);
                if (groundWarning)
                {
                    link.Marker.transform.position = endpoint + Vector3.up * 0.015f;
                    link.Marker.SetColor(pulse);
                }
                if (link.Knife) link.Knife.SetConducting(_stage == Stage.Grounded && !groundWarning);
            }

            var damaging = HasGroundedLinks && !groundWarning;
            if (damaging)
            {
                var targets = _owner.Targets;
                for (var i = targets.Count - 1; i >= 0 && isActiveAndEnabled; i--)
                {
                    // Damage can down a player and change the encounter's target list.
                    if (i >= targets.Count) continue;
                    var player = targets[i];
                    if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                    player.Hurtbox.GetWorldCapsule(out var feet, out _, out var radius);
                    feet.y = origin.y;
                    var reach = _tuning.chainWidth * 0.5f + radius;
                    foreach (var link in _links)
                    {
                        var endpoint = link.Knife.transform.position;
                        endpoint.y = origin.y;
                        var incoming = ClosestPoint(origin, endpoint, feet) - feet;
                        if (incoming.sqrMagnitude > reach * reach)
                        {
                            if (!_wasDamaging) continue;
                            // The fixed anchor and moving boss sweep out a triangle between updates.
                            if (!WithinSweep(feet, _previousOrigin, origin, endpoint, reach, out incoming)) continue;
                        }

                        _contacts.Add(player);
                        if (!_previousContacts.Contains(player) || !player.Health.IsInvulnerable)
                            player.Health.TryTakeDamage(_tuning.chainDamage,
                                incoming.sqrMagnitude > 0.0001f ? incoming.normalized : (origin - feet).normalized, _owner);
                        break;
                    }
                }
                (_previousContacts, _contacts) = (_contacts, _previousContacts);
                _contacts.Clear();
            }

            _previousOrigin = origin;
            if (damaging && !_wasDamaging) _owner.AttackAudio?.StartTether(this);
            if (!damaging && _wasDamaging) _owner.AttackAudio?.StopTether(this);
            _wasDamaging = damaging;
        }

        private void OnDisable()
        {
            _wasDamaging = false;
            foreach (var link in _links)
                if (link.Knife) link.Knife.SetConducting(false);
            if (_owner) _owner.AttackAudio?.StopTether(this);
        }

        private Vector3 GroundOrigin()
        {
            var origin = _owner.Movement.Position;
            origin.y = _owner.ArenaGroundY + 0.10f;
            return origin;
        }

        private static Vector3 ClosestPoint(Vector3 start, Vector3 end, Vector3 point)
        {
            var segment = end - start;
            var lengthSquared = segment.sqrMagnitude;
            return lengthSquared > 0f
                ? start + segment * Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared)
                : start;
        }

        private static bool WithinSweep(Vector3 point, Vector3 before, Vector3 after, Vector3 anchor,
            float reach, out Vector3 incoming)
        {
            incoming = ClosestPoint(before, anchor, point) - point;
            if (incoming.sqrMagnitude <= reach * reach) return true;
            incoming = ClosestPoint(before, after, point) - point;
            if (incoming.sqrMagnitude <= reach * reach) return true;

            var area = Vector3.Cross(after - before, anchor - before).y;
            if (Mathf.Abs(area) < 0.000001f) return false;
            return Vector3.Cross(after - before, point - before).y * area >= 0f
                && Vector3.Cross(anchor - after, point - after).y * area >= 0f
                && Vector3.Cross(before - anchor, point - anchor).y * area >= 0f;
        }
    }
}
