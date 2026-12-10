using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

namespace Game50033
{
    public class Minion : MonoBehaviour
    {
        // private GameSession _session;
        private BaseBoss _boss;
        private Animator _animator;
        private SpriteRenderer _sr;
        private AudioSource _audio;
        private float _timer;
        private bool _attacking;

        [SerializeField] private BaseTelegraphEffect telegraphPrefab;
        [SerializeField] private MinionProjectile projectilePrefab;
        [SerializeField] private float attackCooldown = 10f;
        [SerializeField] private float startingTimer = 5f;
        [SerializeField] private float windUpTime = 1f;
        [SerializeField] private float range = 12f;
        [SerializeField] private float shotHeight = 0.5f;
        [SerializeField] private Transform minionPositioning;
        [Tooltip("Optional turn points walked through in order before Minion Positioning, to route around walls.")]
        [SerializeField] private Transform[] walkInPath = System.Array.Empty<Transform>();
        [SerializeField] private float moveSpeed = 10f;
        [SerializeField] private AudioClip projectileSound;
        private static readonly int IsWalkingId = Animator.StringToHash("IsWalking");
        private static readonly int WindUpId = Animator.StringToHash("WindUpAttack");
        private static readonly int ReleaseId = Animator.StringToHash("ReleaseAttack");
        private bool _arrived;


        private void Awake()
        {
            // _session = FindFirstObjectByType<GameSession>();
            _boss = FindFirstObjectByType<BaseBoss>();
            _animator = GetComponentInChildren<Animator>();
            _sr = GetComponentInChildren<SpriteRenderer>();
            _audio = GetComponent<AudioSource>();
            _timer = startingTimer;
        }

        private void OnEnable()
        {
            _arrived = false;
            StartCoroutine(WalkIn());
        }

        private IEnumerator WalkIn()
        {
            foreach (var point in walkInPath)
                if (point != null) yield return WalkTo(point.position);
            yield return WalkTo(minionPositioning.position);

            _animator.SetBool(IsWalkingId, false);
            _sr.flipX = 0f < transform.position.x;
            _arrived = true;
        }

        private IEnumerator WalkTo(Vector3 target)
        {
            while (Vector3.Distance(transform.position, target) > 0.05f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
                _animator.SetBool(IsWalkingId, true);
                yield return null;
            }
        }

        private void Update()
        {
            // the first shot counts from when the minion appears, not from its arrival, so minions with longer
            // walks in still fire together with the rest (Starting Timer must outlast the longest walk).
            if (!_arrived)
            {
                if (_timer > 0f) _timer -= Time.deltaTime;
                return;
            }
            Shoot();
        }

        private void Shoot()
        {
            if (_attacking) return;

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = attackCooldown;
                StartCoroutine(Attack());
            }
        }

        private IEnumerator Attack()
        {
            Player target = PickTarget();
            if (target == null) yield break;

            _attacking = true;

            Vector3 origin = transform.position;
            Vector3 direction = target.transform.position - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            direction.Normalize();
            Vector3 end = origin + direction * range;

            BaseTelegraphEffect telegraph = null;
            if (telegraphPrefab != null && windUpTime > 0f)
            {
                _animator.SetTrigger(WindUpId);
                telegraph = Instantiate(telegraphPrefab);
                telegraph.Begin(origin, end, windUpTime);
            }

            //if (_animator != null && ReleaseId != 0)


            yield return new WaitForSeconds(windUpTime);

            if (telegraph != null) Destroy(telegraph.gameObject);

            if (projectilePrefab != null)
            {
                Vector3 spawnPoint = origin + Vector3.up * shotHeight;
                _animator.SetTrigger(ReleaseId);
                MinionProjectile projectile = Instantiate(projectilePrefab, spawnPoint, Quaternion.LookRotation(direction));
                if (_audio) _audio.PlayOneShot(projectileSound);
                projectile.Launch(direction, range);
            }

            _attacking = false;
        }

        private Player PickTarget()
        {
            if (_boss == null) return null;

            IReadOnlyList<Player> targets = _boss.Targets;
            if (targets.Count == 0) return null;

            return targets[Random.Range(0, targets.Count)];
        }


    }
}
