namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;

    /// <summary>
    /// Main menu sounds under <c>Assets/Tuning/UI</c> played by <see cref="UIAudio"/>
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Menu Audio", fileName = "MenuAudio")]
    public sealed class MenuAudioTuning : ScriptableObject
    {
        [Tooltip("UI mixer group")]
        public AudioMixerGroup output;

        [Tooltip("Focus or hover moves and variants alternate")]
        public SoundCue navigate = new();
        [Tooltip("Option chosen like Start or Quit")]
        public SoundCue confirm = new();
        [Tooltip("Leaving Settings")]
        public SoundCue back = new();
        [Tooltip("Settings opens")]
        public SoundCue settingsOpen = new();
        [Tooltip("Volume slider moves")]
        public SoundCue volumeUp = new();
        public SoundCue volumeDown = new();
    }
}
