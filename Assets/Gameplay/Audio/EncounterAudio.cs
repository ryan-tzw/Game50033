namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class EncounterAudio : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [Tooltip("Encounter whose Discordance level drives rise and drop")]
        [SerializeField] private EncounterManager encounter;
        [Tooltip("Boss to listen to and any IEncounterBoss works")]
        [SerializeField] private MonoBehaviour boss;
        [SerializeField] private FlowAudioTuning flowAudio;
        [SerializeField] private BossAudioTuning bossAudio;

        [SerializeField] private CameraMovement revealCamera;
        [SerializeField] private SceneMusic revealMusic;
        [SerializeField] private bool stopMusicOnResults;
        private AudioSource _ambience;
        private GameSession _session;
        private bool _approached;
        private bool _inBattle;
        private float _nextIdle;
        private IEncounterBoss _boss;
        private bool _playedBossDefeatCue;

        private void Awake()
        {
            if (bossAudio != null && bossAudio.ambience != null)
            {
                _session = FindFirstObjectByType<GameSession>();
                _ambience = gameObject.AddComponent<AudioSource>();
                _ambience.playOnAwake = false;
                _ambience.clip = bossAudio.ambience;
                _ambience.loop = true;
                _ambience.volume = 0f;
                _ambience.priority = 200;
                _ambience.outputAudioMixerGroup = bossAudio.output;
            }
            _boss = boss as IEncounterBoss;
            if (boss != null && _boss == null)
                Debug.LogError($"{boss.name} does not implement {nameof(IEncounterBoss)}.", boss);
        }

        private void OnEnable()
        {
            if (revealCamera != null) revealCamera.FocusReached += BeginBattleAudio;
            if (_ambience != null) _ambience.Play();
            if (gameManager != null)
            {
                gameManager.StateChanged += HandleStateChanged;
                gameManager.EncounterEnding += HandleEncounterEnding;
                gameManager.DefeatActionChanged += PlayResultNavigate;
            }
            if (encounter != null) encounter.DiscordanceLevelChanged += HandleDiscordanceLevel;
            if (_boss != null)
            {
                _boss.Damaged += HandleBossDamaged;
                _boss.PhaseChanged += HandleBossPhase;
                _boss.Defeated += HandleBossDefeated;
                if (_boss is DogBoss dog) dog.FinalStrikeStarted += PlayBossDefeatCue;
            }
        }

        private void OnDisable()
        {
            if (revealCamera != null) revealCamera.FocusReached -= BeginBattleAudio;
            if (_ambience != null) _ambience.Stop();
            if (gameManager != null)
            {
                gameManager.StateChanged -= HandleStateChanged;
                gameManager.EncounterEnding -= HandleEncounterEnding;
                gameManager.DefeatActionChanged -= PlayResultNavigate;
            }
            if (encounter != null) encounter.DiscordanceLevelChanged -= HandleDiscordanceLevel;
            if (_boss != null)
            {
                _boss.Damaged -= HandleBossDamaged;
                _boss.PhaseChanged -= HandleBossPhase;
                _boss.Defeated -= HandleBossDefeated;
                if (_boss is DogBoss dog) dog.FinalStrikeStarted -= PlayBossDefeatCue;
            }
            // pending results sting belongs to this scene
            CancelInvoke();
        }

        private void Start()
        {
            if (flowAudio != null) flowAudio.sceneTransition?.PlayTransition(flowAudio.output);
        }

        private void HandleStateChanged(GameState previous, GameState next)
        {
            // the fight is over whatever follows it (results, or a Full Set loss's bus ride with its own music).
            if (_inBattle && next != GameState.Encounter)
            {
                _inBattle = false;
                if (revealMusic != null || stopMusicOnResults) MusicManager.Current?.StopMusic();
            }
            switch (next)
            {
                case GameState.Encounter:
                    if (revealCamera == null) BeginBattleAudio();
                    break;
                case GameState.Victory:
                    Invoke(nameof(PlayVictory), ResultsDelay);
                    break;
            }
        }

        // the defeat sting marks the lost fight itself, so a Full Set loss plays it under the fade to the bus ride.
        private void HandleEncounterEnding(bool victory)
        {
            if (!victory) Invoke(nameof(PlayDefeat), ResultsDelay);
        }

        private void BeginBattleAudio()
        {
            if (_inBattle || bossAudio == null || (gameManager != null && gameManager.IsShowingResults)) return;
            _inBattle = true;
            _nextIdle = Time.time + bossAudio.idleInterval;
            if (encounter != null && encounter.HasBossReveal)
            {
                var tuning = gameManager && gameManager.Flow ? gameManager.Flow.bossReveal : null;
                if (revealMusic && tuning) revealMusic.ApplyWithFade(tuning.soundtrackFadeSeconds);
                return;
            }

            revealMusic?.Apply();
            bossAudio.intro.Play(bossAudio.output);
        }

        private void Update()
        {
            if (AudioListener.pause) return;
            if (_ambience == null) return;
            if (!_approached && !_inBattle && _session != null && revealCamera != null && !bossAudio.approach.IsEmpty)
            {
                foreach (var player in _session.LivingPlayers)
                {
                    if (player == null || boss == null) continue;
                    if (Vector3.Distance(player.transform.position, boss.transform.position) > bossAudio.approachDistance) continue;
                    _approached = true;
                    bossAudio.approach.Play(bossAudio.output);
                    break;
                }
            }
            float level = _inBattle ? bossAudio.combatLevel : bossAudio.explorationLevel;
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, level,
                bossAudio.explorationLevel * Time.deltaTime / Mathf.Max(0.05f, bossAudio.fadeSeconds));
            if (_inBattle && Time.time >= _nextIdle && boss != null && boss.isActiveAndEnabled)
            {
                _nextIdle = Time.time + bossAudio.idleInterval;
                if (boss is BaseBoss { State: BossState.Waiting or BossState.Positioning })
                    bossAudio.idle.Play(bossAudio.output);
            }
        }

        private float ResultsDelay => flowAudio != null ? flowAudio.resultsDelay : 0f;

        private void PlayVictory() => PlayFlow(flowAudio != null ? flowAudio.victory : null);
        private void PlayDefeat() => PlayFlow(flowAudio != null ? flowAudio.defeat : null);

        // boss raises Damaged per hit and the cue interval stops stacking
        private void HandleBossDamaged(HitInfo hit, float applied)
        {
            if (bossAudio != null && applied > 0f) bossAudio.hurt.Play(bossAudio.output);
        }

        private void HandleBossPhase(int phase)
        {
            if (bossAudio != null) bossAudio.phaseChange.Play(bossAudio.output);
        }

        private void HandleBossDefeated(IEncounterBoss defeated) => PlayBossDefeatCue();

        private void PlayBossDefeatCue()
        {
            if (_playedBossDefeatCue) return;
            _playedBossDefeatCue = true;
            if (bossAudio != null) bossAudio.defeated.Play(bossAudio.output);
        }

        private void HandleDiscordanceLevel(int previous, int level)
        {
            if (flowAudio == null) return;
            PlayFlow(level > previous ? flowAudio.discordanceRise : flowAudio.discordanceDrop);
        }

        /// One tick per countdown second from the victory circle
        public void PlayCountdownTick() => PlayFlow(flowAudio != null ? flowAudio.countdownTick : null);

        /// Ready circle countdown finished
        public void PlayReadyCircleComplete() => PlayFlow(flowAudio != null ? flowAudio.readyCircleComplete : null);

        private void PlayResultNavigate() => PlayFlow(flowAudio != null ? flowAudio.resultNavigate : null);

        private void PlayFlow(SoundCue cue)
        {
            if (cue != null && flowAudio != null) cue.Play(flowAudio.output);
        }
    }
}
