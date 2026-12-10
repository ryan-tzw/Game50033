namespace Game50033
{
    using UnityEngine;

    public enum SceneMusicMode { Keep, Play, Silence, OnReveal }

    [DefaultExecutionOrder(-800)]
    [DisallowMultipleComponent]
    public sealed class SceneMusic : MonoBehaviour
    {
        [SerializeField] private MusicManager managerPrefab;
        [SerializeField] private SceneMusicMode mode = SceneMusicMode.Play;
        [SerializeField] private AudioClip music;
        [Tooltip("Track level before the Music group and slider")]
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        internal bool IsPlaying => MusicManager.Current && MusicManager.Current.IsPlaying(music);

        private void Awake()
        {
            if (MusicManager.Current == null && managerPrefab != null) Instantiate(managerPrefab);
            if (mode == SceneMusicMode.OnReveal)
            {
                MusicManager.Current?.StopMusic();
                if (music && music.loadState == AudioDataLoadState.Unloaded) music.LoadAudioData();
            }
        }
        private void Start()
        {
            if (mode == SceneMusicMode.OnReveal) return;
            Apply();
        }
        public void Apply() => ApplyWithFade(null);

        internal void ApplyWithFade(float? fadeSeconds)
        {
            var manager = MusicManager.Current;
            if (manager == null || mode == SceneMusicMode.Keep) return;
            if (mode == SceneMusicMode.Silence) manager.StopMusic();
            else manager.PlayMusic(music, volume, fadeSeconds);
        }
    }
}
