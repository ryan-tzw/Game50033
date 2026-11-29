namespace Game50033
{
    using System.Collections;
    using UnityEngine;

    public class MafiaBoss : BaseBoss
    {
        [Header("Phase Changes")]
        public GameObject terrainBossBlockage;

        protected override IEnumerator PreparePhaseTransition()
        {
            var deadline = Time.time + 4f;
            Movement.MoveTowards(Vector3.zero);
            while (Time.time < deadline && new Vector2(transform.position.x, transform.position.z).sqrMagnitude > 0.04f)
                yield return null;
            Movement.StopMovement();
        }

        protected override void HandlePhaseChange(int phaseNumber)
        {
            foreach (var minion in FindObjectsByType<MinionBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                minion.gameObject.SetActive(true);
            if (terrainBossBlockage)
            {
                var boundary = Instantiate(terrainBossBlockage, Vector3.zero, Quaternion.identity);
                var attack = boundary.GetComponent<TerrainBossBlockage>();
                attack.Setup(this);
                attack.Attack();
            }

            base.HandlePhaseChange(phaseNumber);
        }
    }
}
