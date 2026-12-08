using System.Collections;
using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaShotgunAttack : TargetedBossAttack
    {
        [SerializeField] private ConeTelegraph coneWarning;
        [SerializeField] private MafiaShotgunTuning tuning;

        private ConeTelegraph _warning;
        private MafiaShotgunBlast _blast;

        public override bool CanStart => base.CanStart && coneWarning;

        protected override void FireAttack(Player player) => StartCoroutine(FireCone(player));

        private IEnumerator FireCone(Player target)
        {
            var origin = boss.transform.position;
            var aim = target ? RetrievePlayerPosition(target) : origin;
            var flat = aim - origin;
            flat.y = 0f;
            if (flat.sqrMagnitude < .0001f)
                aim = origin + (boss.Movement.FlipX ? Vector3.right : Vector3.left);

            _warning = Instantiate(coneWarning, transform);
            _warning.Begin(origin, aim, windUpTime);
            var cone = _warning.Area;
            if (bossWindUpAnimationId != 0) boss.PlayAnimationTrigger(bossWindUpAnimationId);
            if (windUpTime > 0f) yield return new WaitForSeconds(windUpTime);

            HideWarning();
            if (!boss || !boss.isActiveAndEnabled || boss.IsDefeated) yield break;

            PlayReleaseSound();
            if (bossAttackAnimationId != 0) boss.PlayAnimationTrigger(bossAttackAnimationId);

            var players = boss.Targets;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                player.Hurtbox.GetWorldCapsule(out var bottom, out var top, out _);
                var centre = (bottom + top) * .5f;
                if (!cone.Contains(centre)) continue;
                var incoming = cone.Origin - centre;
                incoming.y = 0f;
                if (incoming.sqrMagnitude < .0001f) incoming = -cone.Forward;
                if (player.Health.TryTakeDamage(_attackDamage, incoming.normalized)) PlayImpactSound();
            }

            if (!tuning || !tuning.material || !tuning.pellet) yield break;
            var visual = new GameObject("Shotgun discharge") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            visual.transform.SetParent(transform, false);
            _blast = visual.AddComponent<MafiaShotgunBlast>();
            _blast.Begin(cone, tuning, boss.GetComponentInChildren<SpriteRenderer>());
        }

        private void HideWarning()
        {
            if (!_warning) return;
            _warning.gameObject.SetActive(false);
            Destroy(_warning.gameObject);
            _warning = null;
        }

        public override void Cancel()
        {
            HideWarning();
            if (_blast)
            {
                _blast.gameObject.SetActive(false);
                Destroy(_blast.gameObject);
                _blast = null;
            }
            base.Cancel();
        }
    }
}
