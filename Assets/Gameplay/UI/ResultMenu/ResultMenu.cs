namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;

    public class ResultMenu : MonoBehaviour
    {
        private GameSession _session;
        [SerializeField] private Text battleOutcome;
        [SerializeField] private Text battleTime;
        [SerializeField] private Text battleGrade;
        [SerializeField] private EncounterManager encounterManager;
        [SerializeField] private GameObject playerStatsPrefab;
        [SerializeField] private List<Sprite> playerImage;
        [SerializeField] private List<GameObject> playerPrefab;
        [SerializeField] private List<GameObject> achievementPrefab;
        private Color _victoryColor = new Color(1f, 1f, 0.4f);
        private Color _defeatColor = new Color(0.9f, 0.3f, 0.3f);
        private Text _playerNameAndDmg;
        private IReadOnlyList<Player> Players => _session != null ? _session.Players : Array.Empty<Player>();

        private void OnEnable()
        {
            _session = FindFirstObjectByType<GameSession>();
            ShowBattleStats();
            ShowPlayerStats();
        }
        private void ShowBattleStats()
        {
            // Change battle outcome - defeat/ victory
            battleOutcome.text = encounterManager.BattleOutcome;
            battleOutcome.color = (encounterManager.BattleOutcome == "VICTORY")? _victoryColor: _defeatColor;
            // Change letter score
            battleGrade.text = encounterManager.GetBattleScoreGrade();
            // Change battle time
            float seconds = Mathf.Max(0f, encounterManager.FightTime);
            battleTime.text = ($"Battle Duration: {(int)(seconds / 60f)}:{(int)(seconds % 60f):00}");
        }
        private void ShowPlayerStats()
        {
            // Calculate how many players there are and determine position of each chara, 240 x gap; y = -150
            int startingPosition = (Players.Count - 1) * -120;
            foreach (Player player in Players)
            {
                Vector3 spawnPosition = new Vector3(startingPosition, -150, 0);
                GameObject newPlayerStat = Instantiate(playerStatsPrefab, this.transform, false);
                newPlayerStat.transform.localPosition = spawnPosition;

                // Change name text and colour; Change dmg text
                var name = player.Character.DisplayName;
                int dmg = encounterManager.GetPlayerTotalDMG(player);
                var colour = player.Character.Tint;
                _playerNameAndDmg = newPlayerStat.GetComponentInChildren<Text>();
                _playerNameAndDmg.text = $"{name}\n{dmg} dmg";
                _playerNameAndDmg.color = colour;

                GameObject newPlayerImage = null;
                // Set chara image based on name & battle outcome
                switch (name)
                {
                    case "Cymbals":
                        newPlayerImage = Instantiate(playerPrefab[0], newPlayerStat.transform);
                        break;
                    case "Guitar":
                        newPlayerImage = Instantiate(playerPrefab[1], newPlayerStat.transform);
                        break;
                    case "Flute":
                        newPlayerImage = Instantiate(playerPrefab[2], newPlayerStat.transform);
                        break;
                    case "Trombone":
                        newPlayerImage = Instantiate(playerPrefab[3], newPlayerStat.transform);
                        break;
                }

                if (newPlayerImage != null)
                {
                    Image playerImg = newPlayerImage.GetComponentInChildren<Image>();
                    playerImg.sprite = (encounterManager.BattleOutcome == "VICTORY")? playerImage[1] : playerImage[0];
                }

                // Set achievement icon and text if any
                int achievement = encounterManager.GetPlayerAchievements(player);
                if (achievement >= 0)
                {
                    GameObject newPlayerAchi = Instantiate(achievementPrefab[achievement], newPlayerStat.transform);
                }

                startingPosition += 240;
            }
        }
    }
}
