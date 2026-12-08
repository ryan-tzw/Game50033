using UnityEngine;

namespace Game50033
{
    public sealed class DogBoneAttack : TargetedBossAttack
    {
        protected override TelegraphInfo ConfigureWarning(TelegraphInfo info)
        {
            if (!_projectile.TryGetComponent<SphereCollider>(out var sphere)) return info;

            var launch = transform.position;
            var direction = (info.To - launch).normalized;
            var scale = sphere.transform.lossyScale;
            var radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            // include the straight projectile's existing expiry grace period.
            var reach = Mathf.Max(0f, projectileSpeed * projectileSpeedMultiplier) * (activeTime + .1f);
            var origin = launch + Vector3.Scale(sphere.center, scale);
            info.From = new Vector3(origin.x, info.From.y, origin.z);
            info.To = info.From + new Vector3(direction.x, 0f, direction.z) * reach;
            info.Width = 2f * radius;
            return info;
        }
    }
}
