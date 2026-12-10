using UnityEngine;

namespace Game50033
{
    [RequireComponent(typeof(Rigidbody))]
    public class MinionProjectile : MonoBehaviour, IParryable
    {
        [SerializeField] private float speed = 8f;
        [SerializeField] private int damage = 1;
        [SerializeField] private LayerMask wallLayers;   

        private Vector3 _direction;
        private float _maxDistance;
        private float _travelled;

        public bool CanBeParried => isActiveAndEnabled;
        public Vector3 ParryPosition => transform.position;
        public float ParryRadius => 0f;

        // a parry shield ends the shot where it was met.
        public void OnParried(Player parrier, Vector3 point)
        {
            transform.position = point;
            Destroy(gameObject);
        }

        public void Launch(Vector3 direction, float maxDistance)
        {
            _direction = direction.normalized;
            _maxDistance = maxDistance;
            _travelled = 0f;
        }

        private void Update()
        {
            float step = speed * Time.deltaTime;
            transform.position += _direction * step;

            _travelled += step;
            if (_travelled >= _maxDistance) Destroy(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<Player>();
            if (player != null)
            {
                player.Health.TryTakeDamage(damage, transform.position - player.transform.position);
                Destroy(gameObject);
                return;
            }

            if ((wallLayers.value & (1 << other.gameObject.layer)) != 0)
                Destroy(gameObject);
        }
    }
}