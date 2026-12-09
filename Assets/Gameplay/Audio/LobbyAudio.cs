namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Lobby sounds called from the join browse confirm and ready code
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private LobbyAudioTuning tuning;

        private void Awake() => ResolveSource();

        private bool ResolveSource()
        {
            if (source == null)
            {
                var session = FindFirstObjectByType<GameSession>();
                if (session != null) source = session.GetComponent<AudioSource>();
            }
            if (source != null) source.ignoreListenerPause = true;
            return source != null;
        }

        public void PlayJoin() => Play(tuning != null ? tuning.playerJoined : null);
        public void PlayLeave() => Play(tuning != null ? tuning.playerLeft : null);

        /// Highlight moved so pass the new character to layer its class cue
        public void PlayBrowse(CharacterDefinition highlighted = null)
        {
            if (tuning == null) return;
            Play(tuning.browse);
            if (highlighted == null || tuning.classSelect == null) return;
            foreach (var entry in tuning.classSelect)
            {
                if (string.IsNullOrEmpty(entry.nameContains) || entry.cue == null) continue;
                if (highlighted.DisplayName.IndexOf(entry.nameContains, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                Play(entry.cue);
                return;
            }
        }

        /// Character picked and the player is ready\
        public void PlayConfirm()
        {
            if (tuning == null) return;
            Play(tuning.confirm);
            Play(tuning.ready);
        }

        // how long the confirm cues take
        public float ConfirmLength => tuning == null ? 0f : Mathf.Max(tuning.confirm.LongestClip, tuning.ready.LongestClip);

        public void PlayInvalid() => Play(tuning != null ? tuning.invalid : null);

        /// Player unreadied and back to browsing
        public void PlayBack() => Play(tuning != null ? tuning.unready : null);

        public void PlayCountdownTick() => Play(tuning != null ? tuning.countdownTick : null);
        public void PlayStartGame() => Play(tuning != null ? tuning.startGame : null);

        private void Play(SoundCue cue)
        {
            if (cue != null && isActiveAndEnabled && ResolveSource()) cue.Play(source);
        }
    }
}
