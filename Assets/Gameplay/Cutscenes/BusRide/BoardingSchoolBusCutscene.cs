namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;

    /// <summary>
    /// The short story ending after a Full Set defeat: all four siblings sit glumly in the boarding school bus
    /// while the road slides past. Its own scene, loaded in place of the boss scene by <see cref="GameManager"/>
    /// (which arrives on black). It plays on start, ends on black and then hands over to the scene's
    /// <see cref="GameManager"/>, which opens the run summary over that black screen. Its music replaces the scene
    /// music through <see cref="MusicManager"/>. Dialogue, if any, comes from its <see cref="CutscenePlayer"/>
    /// Timeline; tuning is in <see cref="BusRideTuning"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardingSchoolBusCutscene : MonoBehaviour
    {
        [Serializable]
        public struct ScrollLayer
        {
            [Tooltip("Its children slide backwards and wrap around.")]
            public Transform root;
            [Tooltip("Length of the strip its children wrap within, world units.")]
            [Min(0.1f)] public float wrapLength;
        }

        [SerializeField] private BusRideTuning tuning;
        [Tooltip("Off only for testing the set in the Editor.")]
        [SerializeField] private bool playOnStart = true;

        [Header("Flow")]
        [Tooltip("This scene's GameManager: told when the ride has ended, and pauses the ride.")]
        [SerializeField] private GameManager gameManager;
        [Tooltip("The run summary, shown once the GameManager opens it.")]
        [SerializeField] private GameObject resultMenu;

        [Header("Cutscene")]
        [Tooltip("Inactive until the ride plays: the director, dialogue view and cutscene player.")]
        [SerializeField] private GameObject cutsceneRoot;
        [SerializeField] private CutscenePlayer cutscenePlayer;
        [SerializeField] private CutsceneDialogueView view;

        [Header("Set")]
        [Tooltip("Bounces gently; the passengers ride inside it.")]
        [SerializeField] private Transform bus;
        [Tooltip("Turned about the world's depth axis at road speed.")]
        [SerializeField] private Transform[] wheels = Array.Empty<Transform>();
        [SerializeField] private ScrollLayer[] layers = Array.Empty<ScrollLayer>();
        [Tooltip("The siblings' seats, tinted to each character in order.")]
        [SerializeField] private SpriteRenderer[] passengers = Array.Empty<SpriteRenderer>();
        [SerializeField] private CharacterDefinition[] riders = Array.Empty<CharacterDefinition>();
        [SerializeField] private TextMesh sign;

        [Header("Audio")]
        [SerializeField] private AudioSource rideSource;

        private static readonly int PlayerTintId = Shader.PropertyToID("_PlayerTint");

        private Vector3 _busRest;
        private bool _riding;
        private float _rideTime;
        private float _busTravel;

        public bool IsPlaying { get; private set; }

        private void Awake()
        {
            if (cutsceneRoot != null) cutsceneRoot.SetActive(false);
            if (resultMenu != null) resultMenu.SetActive(false);
            if (bus != null) _busRest = bus.localPosition;
        }

        private void Start()
        {
            if (playOnStart) Play();
        }

        /// <summary>Plays the ride from black, then hands the black screen over to the GameManager.</summary>
        public void Play()
        {
            if (IsPlaying) return;
            if (tuning == null || cutscenePlayer == null || view == null || cutsceneRoot == null)
            {
                Debug.LogError("BoardingSchoolBusCutscene is missing its tuning or cutscene parts.", this);
                Finish();
                return;
            }

            IsPlaying = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            // the scene arrives on black (the boss scene faded out): stay there a moment before fading in.
            cutsceneRoot.SetActive(true);
            view.HideLine();
            view.SetSkipProgress(0f);
            view.SetFade(1f);
            DressSet();
            yield return new WaitForSecondsRealtime(tuning.holdOnBlackSeconds);

            StartSound(rideSource, tuning.rideSound, tuning.loopRideSound);
            // the ride's own music, or silence.
            MusicManager.Current?.PlayMusic(tuning.music != null ? tuning.music.clip : null,
                tuning.music != null ? tuning.music.volume : 1f);
            _riding = true;

            var finished = false;
            cutscenePlayer.SetFades(tuning.fadeInSeconds, tuning.fadeOutSeconds);
            cutscenePlayer.Finishing += FadeOutSound;
            cutscenePlayer.Play(() => finished = true, gameManager);
            while (!finished) yield return null;

            _riding = false;
            if (rideSource != null) rideSource.Stop();
            IsPlaying = false;
            Finish();
        }

        // the screen is black: the run summary opens over it, or (the F1 ride outside Full Set) the lobby loads.
        private void Finish()
        {
            if (gameManager == null)
            {
                Debug.LogError("BoardingSchoolBusCutscene has no GameManager to hand the run summary to.", this);
                return;
            }
            if (!gameManager.FinishDefeatRide()) return;
            var hud = FindFirstObjectByType<GameplayHUD>();
            if (hud != null) hud.SetHidden(false);
            if (resultMenu != null) resultMenu.SetActive(true);
        }

        private void DressSet()
        {
            for (var i = 0; i < passengers.Length; i++)
            {
                var seat = passengers[i];
                if (seat == null) continue;
                var rider = i < riders.Length ? riders[i] : null;
                seat.gameObject.SetActive(rider != null);
                if (rider == null) continue;
                var block = new MaterialPropertyBlock();
                seat.GetPropertyBlock(block);
                block.SetColor(PlayerTintId, rider.Tint);
                seat.SetPropertyBlock(block);
            }
            if (sign != null)
            {
                sign.text = tuning.signText;
                sign.color = tuning.signColor;
            }
        }

        private void Update()
        {
            if (!_riding || gameManager != null && gameManager.IsGamePaused) return;
            var delta = Time.deltaTime;
            _rideTime += delta;

            // after the departure the road slows down and the bus takes over its speed, driving off ahead.
            var departed = tuning.departAt >= 0f
                ? Mathf.Clamp01((_rideTime - tuning.departAt) / tuning.departBlendSeconds) : 0f;
            departed = departed * departed * (3f - 2f * departed);
            var roadSpeed = tuning.scrollSpeed * (1f - departed);
            _busTravel += tuning.scrollSpeed * departed * delta;

            for (var i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                if (layer.root == null) continue;
                var factor = tuning.layerSpeeds != null && i < tuning.layerSpeeds.Length ? tuning.layerSpeeds[i] : 1f;
                var step = roadSpeed * factor * delta;
                var half = layer.wrapLength * 0.5f;
                foreach (Transform child in layer.root)
                {
                    var position = child.localPosition;
                    position.x -= step;
                    if (position.x < -half) position.x += layer.wrapLength;
                    child.localPosition = position;
                }
            }

            if (bus != null)
            {
                // a steady bounce with a little unevenness, like a road.
                var phase = _rideTime * tuning.bobRate * Mathf.PI * 2f;
                var bounce = Mathf.Abs(Mathf.Sin(phase)) * 0.75f + Mathf.Abs(Mathf.Sin(phase * 0.37f + 1.3f)) * 0.25f;
                bus.localPosition = _busRest + Vector3.up * (bounce * tuning.bobHeight) + Vector3.right * _busTravel;
            }

            var spin = -tuning.scrollSpeed / tuning.wheelRadius * Mathf.Rad2Deg * delta;
            foreach (var wheel in wheels)
                if (wheel != null) wheel.Rotate(0f, 0f, spin, Space.World);
        }

        private static void StartSound(AudioSource source, BusRideTuning.Sound sound, bool loop)
        {
            if (source == null || sound == null || sound.clip == null) return;
            source.clip = sound.clip;
            source.loop = loop;
            source.volume = sound.volume;
            source.Play();
        }

        // the sound goes out with the picture.
        private void FadeOutSound()
        {
            MusicManager.Current?.StopMusic();
            StartCoroutine(FadeRideSound(tuning.fadeOutSeconds));
        }

        private IEnumerator FadeRideSound(float seconds)
        {
            if (rideSource == null) yield break;
            var volume = rideSource.volume;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                rideSource.volume = volume * (1f - t / seconds);
                yield return null;
            }
            rideSource.volume = 0f;
        }
    }
}
