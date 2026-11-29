namespace Game50033
{
    using UnityEngine;

    public class BossMovement : MonoBehaviour
    {
        [SerializeField] protected float BossMovementSpeed = 5f;

        private Rigidbody _rb;
        private SpriteRenderer _sr;
        private Vector3? _destination;

        public bool IsMoving => _rb && _rb.linearVelocity.sqrMagnitude > 0.01f;
        public bool FlipX => _sr.flipX;
        internal bool UpdatesFacing { get; set; } = true;
        internal Vector3 Position => _rb.position;

        internal void Initialize()
        {
            _rb = GetComponent<Rigidbody>();
            _sr = GetComponentInChildren<SpriteRenderer>();
        }

        protected virtual void FixedUpdate()
        {
            if (!_destination.HasValue) return;

            var offset = _destination.Value - _rb.position;
            offset.y = 0f;
            var velocity = Vector3.ClampMagnitude(offset / Time.fixedDeltaTime, GetPositioningSpeed(offset.magnitude));
            velocity.y = _rb.linearVelocity.y;
            _rb.linearVelocity = velocity;
        }

        protected virtual float GetPositioningSpeed(float distance) => BossMovementSpeed;

        internal void MoveTowards(Vector3 destination)
        {
            _destination = destination;
        }

        private void OnDisable()
        {
            if (_rb) StopMovement();
        }

        public virtual void StopMovement()
        {
            _destination = null;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }

        public void FaceTowards(Vector3 position)
        {
            var x = position.x - _rb.position.x;
            if (UpdatesFacing && _sr && Mathf.Abs(x) >= 0.01f)
                _sr.flipX = x > 0f;
        }
    }
}
