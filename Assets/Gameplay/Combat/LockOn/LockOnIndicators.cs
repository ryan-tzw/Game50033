namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameSession))]
    internal sealed class LockOnIndicators : MonoBehaviour
    {
        [SerializeField] private LockOnIndicator indicatorPrefab;

        private readonly Dictionary<Behaviour, LockOnIndicator> _indicators = new();
        private readonly Dictionary<Player, Behaviour> _targets = new(4);
        private GameSession _session;

        private void OnEnable()
        {
            _session = GetComponent<GameSession>();
            _session.PlayerRegistered += Observe;
            _session.PlayerUnregistered += Unobserve;
            foreach (var player in _session.Players) Observe(player);
        }

        private void Observe(Player player)
        {
            if (!player) return;
            player.AutoTargetChanged += OnTargetChanged;
            OnTargetChanged(player, player.AutoTarget);
        }

        private void Unobserve(Player player)
        {
            player.AutoTargetChanged -= OnTargetChanged;
            Release(player);
        }

        private void OnTargetChanged(Player player, Behaviour target)
        {
            Release(player);
            if (!indicatorPrefab || !AttackTargeting.IsValidTarget(target)) return;

            if (!_indicators.TryGetValue(target, out var indicator) || !indicator)
            {
                // Keep the quad at scene root so its world-unit scale is independent of the target.
                indicator = Instantiate(indicatorPrefab);
                indicator.Follow(target);
                _indicators[target] = indicator;
            }

            _targets[player] = target;
            indicator.SetPlayer(player, true);
        }

        private void Release(Player player)
        {
            if (!_targets.Remove(player, out var target) || !_indicators.TryGetValue(target, out var indicator)) return;
            if (indicator)
            {
                indicator.SetPlayer(player, false);
                if (indicator.HasPlayers) return;
                RemoveIndicator(indicator);
            }
            _indicators.Remove(target);
        }

        private static void RemoveIndicator(LockOnIndicator indicator)
        {
            indicator.gameObject.SetActive(false);
            Destroy(indicator.gameObject);
        }

        private void OnDisable()
        {
            if (_session)
            {
                _session.PlayerRegistered -= Observe;
                _session.PlayerUnregistered -= Unobserve;
                foreach (var player in _session.Players)
                    if (player != null) player.AutoTargetChanged -= OnTargetChanged;
            }

            foreach (var indicator in _indicators.Values)
                if (indicator) RemoveIndicator(indicator);
            _indicators.Clear();
            _targets.Clear();
        }
    }
}
