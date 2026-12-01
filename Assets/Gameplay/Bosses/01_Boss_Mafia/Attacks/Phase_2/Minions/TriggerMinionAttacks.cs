namespace Game50033
{
    using Unity.VisualScripting;
    using UnityEngine;

    public class TriggerMinionAttacks : TargetedBossAttack
    {
        [SerializeField] private MinionBehaviour[] minions;

        protected override void FireAttack(Player player)
        {
            // BossAttacks calls Attack right after spawning this and before Start fills the minion references
            if (minions == null || minions.Length == 0)
                minions = FindObjectsByType<MinionBehaviour>(FindObjectsSortMode.None);

            foreach (MinionBehaviour minion in minions)
            {
                if (minion == null || !minion.isActiveAndEnabled) continue;
                minion.TriggerAttack = true;
                PlayReleaseSound();
            }
        }
    }
}
