using System.Collections.Generic;
using UnityEngine;

namespace Game50033
{
    [RequireComponent(typeof(SphereCollider))]
    public sealed class FetchProjectile : BaseBossProjectile
    {
        private bool _landingPending;

        protected override void OnArrival() => _landingPending = true;

        public override void OnTriggerEnter(Collider other)
        {
            // Player contact is resolved once at landing.
            if (!other.TryGetComponent<Player>(out _)) base.OnTriggerEnter(other);
        }

        protected override void LateUpdate()
        {
            if (_landingPending && !_destroying)
            {
                _landingPending = false;
                // Resolve after player movement and projectile parry in update()
                DamageOverlappingPlayers();
                DestroyProjectile();
            }
            base.LateUpdate();
        }

        private void DamageOverlappingPlayers()
        {
            var sphere = GetComponent<SphereCollider>();
            if (!sphere.enabled) return;

            var scale = sphere.transform.lossyScale;
            var radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var center = sphere.transform.TransformPoint(sphere.center);

            Physics.SyncTransforms();
            var hits = Physics.OverlapSphere(center, radius, Physics.AllLayers, QueryTriggerInteraction.Collide);
            var attemptedPlayers = new HashSet<Player>();
            foreach (var hit in hits)
            {
                if (!hit.TryGetComponent<Player>(out var player)
                    || Physics.GetIgnoreLayerCollision(sphere.gameObject.layer, hit.gameObject.layer)
                    || Physics.GetIgnoreCollision(sphere, hit)
                    || !attemptedPlayers.Add(player)) continue;

                TryDamagePlayer(player);
            }
        }
    }
}
