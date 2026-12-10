namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Serialization;

    /// <summary>
    /// Authored order of the game: the lobby, then the scenes of one run (cutscenes and encounters)
    /// in the order they are played. Read by each scene's GameManager; holds no runtime state.
    /// Scene names must match the scenes listed in Build Profiles / Build Settings.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Game Flow", fileName = "GameFlow")]
    public sealed class GameFlow : ScriptableObject
    {
        [SerializeField] internal CrescendoTransitionTuning transitions;
        [SerializeField] internal BossEncounterRevealTuning bossReveal;

        [Tooltip("Scene where players join and pick characters. Runs start here and return here.")]
        public string lobbyScene = SceneNames.Lobby;
        public string homeScene = SceneNames.MainMenu;

        [Tooltip("Story intro played after Main Menu > Start, before the lobby. Leave empty to go straight to the lobby.")]
        public string introScene = SceneNames.Intro;

        [Tooltip("Story cutscene scene loaded in place of the boss scene after a Full Set defeat; it opens the run "
            + "summary when it ends. Leave empty to open the summary in the boss scene straight away.")]
        public string defeatRideScene = SceneNames.BoardingSchoolBus;
        [Tooltip("Seconds the lost fight stays on screen before the fade to black into the defeat ride.")]
        [Min(0f)] public float defeatRideHoldSeconds = 0.8f;
        [Tooltip("Seconds the lost fight takes to fade to black before the defeat ride scene loads. The defeat "
            + "sting plays under it; the arena's sounds stop when the scene changes, at full black.")]
        [Min(0f)] public float defeatRideFadeSeconds = 1.8f;

        [Tooltip("Scenes played in order after the lobby. After the last one the game returns to the lobby.")]
        // public string[] runScenes = { SceneNames.Cutscene1, SceneNames.Game };
        public string[] runScenes = { "BossOneScene", "MafiaTest", "Boss3" };

        [Tooltip("Display names for unreached Full Set encounters, in the same order as Run Scenes.")]
        public string[] fullSetBossNames = { "Black Bolt", "Valentino", "DJ Bot" };

        public ResultSettings results = new();

        [Serializable]
        public sealed class ResultSettings
        {
            [Tooltip("Defeat: seconds after the fight ends before A / E ready presses count, so a press meant as an attack doesn't skip the results.")]
            [FormerlySerializedAs("readyInputDelay")]
            [Min(0f)] public float defeatReadyDelay = 0.5f;

            [Tooltip("Victory: seconds every player must stand in the ready circle before the next scene loads. Leaving cancels it.")]
            [Min(0f)] public float victoryCountdownSeconds = 3f;
        }

        public bool IsLobby(string sceneName) => sceneName == lobbyScene;

        public string FirstRunScene => runScenes != null && runScenes.Length > 0 ? runScenes[0] : lobbyScene;

        internal int RunIndex(string sceneName) => runScenes == null ? -1 : Array.IndexOf(runScenes, sceneName);

        internal string FullSetBossName(int index) => fullSetBossNames != null && index < fullSetBossNames.Length
            && !string.IsNullOrWhiteSpace(fullSetBossNames[index]) ? fullSetBossNames[index] : runScenes[index];

        /// <summary>The scene after <paramref name="sceneName"/> in the run; the lobby after the last one or for unknown scenes.</summary>
        public string NextAfter(string sceneName)
        {
            var index = RunIndex(sceneName);
            return index >= 0 && index + 1 < runScenes.Length ? runScenes[index + 1] : lobbyScene;
        }
    }
}
