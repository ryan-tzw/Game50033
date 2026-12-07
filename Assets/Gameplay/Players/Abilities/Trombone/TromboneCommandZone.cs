namespace Game50033
{
    using System;
    using Game50033.Examples;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public class TromboneCommandZone : MonoBehaviour
    {
        [SerializeField] private TromboneTuning tuning;
        private float Radius => tuning != null ? tuning.commandZone.radius : 0f;
        [SerializeField] private Reverberation sustainReverberationPrefab;
        [Tooltip("Optional child GameObject displaying the Command Zone area.")]
        [SerializeField] private GameObject visualRoot;

        private Player _owner;
        private Scene _arenaScene;
        private bool _ended;
        private AudioSource _hum;

        internal Player PresentationOwner => _owner;
        internal event Action<TromboneCommandZone> Ended;

        // Keep destroyed owners marked as initialized so they still reach cleanup.
        public bool IsActive => !ReferenceEquals(_owner, null) && !_ended && isActiveAndEnabled;
        public bool IsConfigured => tuning != null && enabled && gameObject.activeSelf
            && sustainReverberationPrefab != null && sustainReverberationPrefab.enabled
            && sustainReverberationPrefab.gameObject.activeSelf
            && sustainReverberationPrefab.Effect is SustainEffect sustain && sustain.IsConfigured
            && GetComponentInChildren<Reverberation>(true) == null;

        public bool IsOwnerInside
        {
            get
            {
                if (!IsActive || !OwnerCanPlay())
                {
                    return false;
                }

                var offset = _owner.transform.position - transform.position;
                offset.y = 0f;
                return offset.sqrMagnitude <= Radius * Radius;
            }
        }

        private bool OwnerCanPlay()
        {
            if (_owner == null || !_owner.isActiveAndEnabled || !_owner.HasActiveInput)
            {
                return false;
            }

            if (_owner.Health.IsDowned)
            {
                return false;
            }

            if (!_owner.Abilities.isActiveAndEnabled)
            {
                return false;
            }

            return _arenaScene.isLoaded && SceneManager.GetActiveScene().handle == _arenaScene.handle;
        }

        private void Awake()
        {
            SetVisualActive(false);
        }

        public void Initialize(Player owner)
        {
            _owner = owner;
            _arenaScene = gameObject.scene;
            SetVisualActive(true);
        }

        private void LateUpdate()
        {
            if (!IsActive)
            {
                return;
            }

            // Check for exit directly because zones always spawn around their owner.
            if (IsOwnerInside)
            {
                _owner.Session?.Debug.RecordAttack(new DebugAttackSnapshot(transform.position, Vector3.forward, 0f,
                    Radius, 360f, Vector3.zero, 1f, live: true));
                return;
            }

            ConsumeZone();
        }

        // the hum belongs to this zone: it starts once when the zone is placed and stops when the zone ends.
        internal void StartHum(SoundCue cue, AudioSource anchor)
        {
            if (cue == null || cue.IsEmpty || anchor == null || !IsActive) return;
            if (_hum == null) _hum = gameObject.AddComponent<AudioSource>();
            _hum.outputAudioMixerGroup = anchor.outputAudioMixerGroup;
            cue.PlayOn(_hum, anchor.volume, loop: true);
        }

        private void StopHum()
        {
            if (_hum != null) _hum.Stop();
        }

        public void ConsumeZone()
        {
            if (BeginConsumption()) SpawnSustain(transform.position, empowered: false);
        }

        internal bool BeginConsumption()
        {
            if (!IsActive) return false;
            // Prevent owner removal or scene cleanup from creating Sustain REV.
            var createReverberation = OwnerCanPlay();
            var visual = createReverberation && visualRoot != null ? visualRoot.GetComponent<TromboneZoneVisual>() : null;
            EndZone(keepVisual: visual != null);
            Destroy(gameObject, visual != null ? visual.PlayConsumption() : 0f);

            return createReverberation;
        }

        internal void SpawnSustain(Vector3 position, bool empowered)
        {
            if (!OwnerCanPlay()) return;

            position.y = transform.position.y;
            var reverberation = Instantiate(sustainReverberationPrefab, position, Quaternion.identity);
            var footprint = new ReverberationFieldShape
            {
                kind = ReverberationFieldShapeKind.Circle,
                outerRadius = Radius,
                stretchFactor = 1f
            };
            reverberation.Initialize(_owner, 1f, footprint, null, keepFullSize: true,
                sustainDamageMultiplier: empowered ? Mathf.Max(1f, tuning.commandZone.specialSustainDamageMultiplier) : 1f,
                fieldEmissionMultiplier: empowered ? 1.3f : 1f, preserveFieldHue: true);
        }

        public void CancelZone()
        {
            EndZone();

            // Queue cleanup before spawning REV; Unity defers destruction until later this frame.
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            StopHum();
            EndZone();
        }

        private void EndZone(bool keepVisual = false)
        {
            if (_ended || ReferenceEquals(_owner, null)) return;
            _ended = true;
            StopHum();
            if (!keepVisual) SetVisualActive(false);
            Ended?.Invoke(this);
        }

        private void SetVisualActive(bool active)
        {
            if (visualRoot != null)
            {
                visualRoot.SetActive(active);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, Radius);
        }
    }
}
