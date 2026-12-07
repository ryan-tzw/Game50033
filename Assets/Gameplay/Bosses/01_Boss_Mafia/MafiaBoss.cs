namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class MafiaBoss : BaseBoss
    {
        [Header("Phase Changes")]
        public GameObject terrainBossBlockage;

        [SerializeField] private List<GameObject> minions;

        protected override IEnumerator PreparePhaseTransition()
        {
            var deadline = Time.time + 4f;
            Movement.FaceTowards(Vector3.zero);
            Movement.MoveTowards(Vector3.zero);
            while (Time.time < deadline && new Vector2(transform.position.x, transform.position.z).sqrMagnitude > 0.04f)
                yield return null;
            Movement.StopMovement();
        }

        protected override void Die()
        {
            //foreach (MinionBehaviour minion in FindObjectsByType<MinionBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            //    minion.gameObject.SetActive(false);
            foreach (var minion in minions)
            {
                minion.gameObject.SetActive(false);
            }
            var ringOfFire = FindFirstObjectByType<TerrainBossBlockage>();
            if (ringOfFire != null)
            {
                foreach (Transform fireChild in ringOfFire.transform)
                {
                    var animator = fireChild.GetComponentInChildren<Animator>();
                    if (animator != null) animator.Play("Hit");
                    Destroy(fireChild.gameObject);
                }
                Destroy(ringOfFire.gameObject);
            }

            base.Die();
        }

        protected override void HandlePhaseChange(int phaseNumber)
        {
            var players = new List<Player>(_session.Players);

            for (int i = 0; i < players.Count; i++)
            {
                float sideOffset = (i - (players.Count - 1) / 2f) * 1.5f;
                Vector3 spot = new Vector3(0f + 1f * sideOffset, 0f, -2f);
                players[i].transform.position = spot;
            }

            //foreach (var minion in FindObjectsByType<MinionBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            //    minion.gameObject.SetActive(true);

            foreach (var minion in minions)
            {
                minion.gameObject.SetActive(true);
            }

            if (terrainBossBlockage)
            {
                var boundary = Instantiate(terrainBossBlockage, Vector3.zero, Quaternion.identity);
                var attack = boundary.GetComponent<TerrainBossBlockage>();
                attack.Setup(this);
                attack.Attack();
                Attacks.BeginRecovery(attack);
            }

            PauseBeforeAttacking();
            base.HandlePhaseChange(phaseNumber);
        }

        IEnumerator PauseBeforeAttacking()
        {
            Attacks.enabled = false;
            yield return new WaitForSeconds(5.0f);
            Attacks.enabled = true;
        }
    }
}
