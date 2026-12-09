namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Events;

    /// <summary>
    /// A target that never dies. Plays visual feedback when hit so players can try their attacks.
    /// </summary>
    public sealed class TrainingDummy : MonoBehaviour, IHittable
    {
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int HitState = Animator.StringToHash("Base Layer.Hit");

        [SerializeField] private Renderer visual;
        [SerializeField] private Animator hitAnimator;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.15f;
        [SerializeField, Min(0f)] private float shakeDistance = 0.08f;
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.2f;
        [SerializeField] private UnityEvent<int> onHit = new();
        [SerializeField] private LobbyTutorial lobbyTutorial;

        private MaterialPropertyBlock _properties;
        private Vector3 _visualRestPosition;
        private Vector3 _shakeDirection;
        private float _hitTime = float.NegativeInfinity;

        public int HitCount { get; private set; }

        public event Action<HitInfo, float> Hit;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            if (visual) _visualRestPosition = visual.transform.localPosition;
        }

        public float TakeHit(in HitInfo hit)
        {
            Debug.Log($"[Dummy] TakeHit {hit.Damage}, listeners: {(Hit != null)}");
            HitCount++;
            _hitTime = Time.time;
            _shakeDirection = transform.InverseTransformDirection(hit.Direction);
            if (hitAnimator) hitAnimator.Play(HitState, 0, 0f);
            onHit.Invoke(HitCount);
            DebugState.RecordPlayerDamage(gameObject.scene, hit, hit.Damage, hit.Damage);
            Hit?.Invoke(hit, hit.Damage);
            return hit.Damage;
        }


        private void Update()
        {
            if (!visual) return;

            var elapsed = Time.time - _hitTime;

            var flash = Mathf.Clamp01(1f - elapsed / flashDuration);
            visual.GetPropertyBlock(_properties);
            _properties.SetFloat(FlashAmountId, flash);
            visual.SetPropertyBlock(_properties);

            var shake = Mathf.Clamp01(1f - elapsed / shakeDuration);
            // Skip the shake calculation before the first hit to avoid NaN positions
            var wobble = shake > 0f ? Mathf.Sin(elapsed * 60f) * shake * shakeDistance : 0f;
            visual.transform.localPosition = _visualRestPosition + _shakeDirection * wobble;
        }


    }
}
