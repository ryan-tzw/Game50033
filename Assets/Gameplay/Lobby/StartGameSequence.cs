namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Opens the tutorial choice when the band gathers in the exit zone.
    /// </summary>
    public sealed class StartGameSequence : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private LobbyAudio lobbyAudio;

        public bool IsRunning { get; private set; }

        internal bool CanOpenTutorialChoice => gameManager && !gameManager.IsGamePaused && !GameManager.IsSceneLoading;

        internal bool Begin()
        {
            if (IsRunning || !gameManager || !gameManager.TryOpenTutorialPrompt()) return false;

            IsRunning = true;
            lobbyAudio?.PlayStartGame();
            return true;
        }
    }
}
