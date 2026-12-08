namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class MafiaBoss : BaseBoss
    {
        [Header("Phase Changes")]
        [SerializeField] private MafiaFireTuning fireTuning;
        [SerializeField] private float fireGroundY;
        [SerializeField] private BoxCollider fireWestWall, fireSouthWall, fireEastWall, fireNorthWall;
        [SerializeField] private List<GameObject> minions = new();

        private MafiaFireHazards _fire;

        internal MafiaFireTuning FireTuning => fireTuning;
        internal float FireGroundY => fireGroundY;
        internal MafiaFireHazards ExistingFire => _fire;
        internal MafiaFireHazards Fire
        {
            get
            {
                if (_fire) return _fire;
                var root = new GameObject("Valentino fire hazards");
                root.transform.position = new Vector3(0f, fireGroundY, 0f);
                _fire = root.AddComponent<MafiaFireHazards>();
                _fire.Initialize(this, fireTuning, FireArenaRect());
                return _fire;
            }
        }

        private Vector4 FireArenaRect()
        {
            var half = fireTuning.fallbackArenaHalfSize;
            return new Vector4(
                fireWestWall ? WallInnerEdge(fireWestWall, Vector3.right) : -half.x,
                fireSouthWall ? WallInnerEdge(fireSouthWall, Vector3.forward) : -half.y,
                fireEastWall ? -WallInnerEdge(fireEastWall, Vector3.left) : half.x,
                fireNorthWall ? -WallInnerEdge(fireNorthWall, Vector3.back) : half.y);
        }

        private static float WallInnerEdge(BoxCollider wall, Vector3 inward)
        {
            // Read the authored box even if the entrance still has this wall disabled.
            var basis = wall.transform;
            var half = wall.size * .5f;
            return Vector3.Dot(basis.TransformPoint(wall.center), inward)
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.right * half.x), inward))
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.up * half.y), inward))
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.forward * half.z), inward));
        }

        protected override IEnumerator PreparePhaseTransition()
        {
            var deadline = Time.time + 4f;
            Movement.FaceTowards(Vector3.zero);
            Movement.MoveTowards(Vector3.zero);
            while (Time.time < deadline && new Vector2(transform.position.x, transform.position.z).sqrMagnitude > 0.04f)
                yield return null;
            Movement.StopMovement();

            if (fireTuning)
            {
                Fire.StartExterior();
                yield return new WaitForSeconds(fireTuning.warningSeconds + fireTuning.damageGrace
                    + fireTuning.spreadSeconds + fireTuning.settleSeconds);
            }
        }

        protected override void Die()
        {
            foreach (var minion in minions)
                minion.gameObject.SetActive(false);
            if (_fire) _fire.StopCombat();
            _fire = null;
            base.Die();
        }

        protected override void OnDisable()
        {
            ClearFire();
            base.OnDisable();
        }

        private void ClearFire()
        {
            if (_fire) _fire.Shutdown();
            _fire = null;
        }

        protected override void HandlePhaseChange(int phaseNumber)
        {
            foreach (var minion in minions)
                minion.gameObject.SetActive(true);
            base.HandlePhaseChange(phaseNumber);
        }
    }
}
