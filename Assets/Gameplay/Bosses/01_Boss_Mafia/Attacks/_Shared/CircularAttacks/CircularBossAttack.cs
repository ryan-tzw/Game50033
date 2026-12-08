namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using System.ComponentModel;
    using UnityEngine;
    using UnityEngine.UIElements;

    // Actually since this is a phase transition it would make more sense to add it under phase transitions (KIV first)
    public class CircularBossAttack : TargetedBossAttack
    {
        [Header("Circular Attack Reference")]
        public int numberOfPoints;
        public float radius;
        public bool rotating;
        [SerializeField] protected bool _rotating;
        public float rotationSpeed;
        private float _rotateAmount;
        public Material newMaterial;
        [SerializeField] private BossTelegraphAppearance warningAppearance;
        private MaterialPropertyBlock _warningProperties;
        private float _warningStartedAt;
        private bool _warningDimmed;

        protected float _elapsed;
        private float _rotationElapsed;

        private Color _nullColor = new Color(0, 0, 0, 0);
        protected Color _matColor;
        protected Color _matColorTranslucent;
        protected bool _blinking;
        protected bool _alreadyBlinked;
        private Quaternion _randomStartRotation;

        protected bool _lingering;
        protected GameObject lingerHolder;
        private float lingeringLifeTime;
        private bool _finishedAttack;

        private bool _swappedMaterial;
        protected List<MeshRenderer> _meshRenderers;

        // the old cast lock included the circular effect's active time in its authored recovery.
        internal override float CastDuration => windUpTime + activeTime;
        // internal override float MandatoryRecovery => Mathf.Max(0f, recoveryTime - activeTime);

        protected virtual Vector3 CastOrigin => Vector3.zero;

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _elapsed = 0f;
            _rotating = false;
            _blinking = false;
            _alreadyBlinked = false;
            _matColor = _nullColor;
            _matColorTranslucent = _nullColor;
            _swappedMaterial = false;
            _meshRenderers = new List<MeshRenderer>();
            _randomStartRotation = Quaternion.Euler(0f, 60 * Random.Range(0, 6), 0f);
            transform.position = new Vector3(0f, 0f, 0f);

            if (windUpTime < 1.0f) windUpTime = 1.0f;
            _lingering = lingeringEffect && lingeringObject;
            _finishedAttack = false;
        }

        protected virtual void Update()
        {
            boss.GetComponentInChildren<Animator>().SetBool("FinishedAttack", _finishedAttack);
            _elapsed += Time.deltaTime;
            if (_blinking && !_alreadyBlinked)
            {
                if (bossWindUpAnimationId != 0 & windUpTime > 0f) boss.PlayAnimationTrigger(bossWindUpAnimationId);
                foreach (MeshRenderer child in GetComponentsInChildren<MeshRenderer>())
                {
                    StartCoroutine(BlinkWarning(child));
                }
                _blinking = false;
            }
            if (_warningProperties != null && !_alreadyBlinked)
            {
                _warningProperties.SetVector("_TelegraphColor", warningAppearance.Pulse(Time.time - _warningStartedAt));
                _warningProperties.SetVector("_WarningFill", new Vector4(1f, _warningDimmed ? .5f : 1f, 0f, 0f));
                foreach (var renderer in _meshRenderers) renderer.SetPropertyBlock(_warningProperties);
            }
            if (_elapsed >= (windUpTime + activeTime - 0.1f))
            {
                _finishedAttack = true;
                Destroy(gameObject, 0.15f);
            }
            if (_alreadyBlinked && _rotating)
            {
                if (!_swappedMaterial && newMaterial != null)
                {
                    _swappedMaterial = false;
                    foreach (MeshRenderer mat in _meshRenderers) mat.material = newMaterial;
                }

                PlayReleaseSound();
                if (_lingering)
                {
                    lingerHolder.SetActive(true);
                    lingerHolder.transform.SetParent(null);
                }
                _rotationElapsed += Time.deltaTime;
                RotateAttack();
            }
        }

        protected override IEnumerator FireShot(Player player, float angle, bool isFirstShot)
        {
            if (lingeringEffect && lingeringObject) lingeringLifeTime = lingeringObject.GetComponent<LingeringEffect>().lifetime;
            if (_lingering)
            {
                lingerHolder = new GameObject("Linger Holder");
                lingerHolder.SetActive(false);
                BoxCollider _col = lingerHolder.AddComponent<BoxCollider>();
                LingeringEffect _le = lingerHolder.AddComponent<LingeringEffect>();
                Rigidbody _rb = lingerHolder.GetComponent<Rigidbody>();
                _rb.constraints = RigidbodyConstraints.FreezePosition | RigidbodyConstraints.FreezeRotation;
                _col.size = new Vector3(0, 0, 0);
                _le.lifetime = lingeringLifeTime;
                _le.persistOnContact = true;
                lingerHolder.transform.SetParent(transform);
            }

            // Code Referenced From: https://www.youtube.com/watch?v=DdAfwHYNFOE
            for (int i = 0; i < numberOfPoints; i++)
            {
                float circumferenceProgress = (float)i / numberOfPoints;
                float currentRadian = circumferenceProgress * 2 * Mathf.PI;

                float xScaled = Mathf.Cos(currentRadian);
                float zScaled = Mathf.Sin(currentRadian);

                float x = xScaled * radius;
                float z = zScaled * radius;

                AttackTowardPoint(new Vector3(x, boss.transform.position.y, z));
                if (!rotating) PlayReleaseSound();
            }
            // geometry is baked around zero. move the mesh, colliders and lingering points together.
            transform.SetPositionAndRotation(CastOrigin, transform.rotation * _randomStartRotation);

            if (_matColor != _nullColor)
            {
                _blinking = true;
            }

            if (rotating)
            {
                _rotateAmount = activeTime * rotationSpeed;
                _rotating = true;
            }
            yield break;
        }

        protected override void FireAttack(Player player)
        {
            StartCoroutine(FireShot(player, 0f, true));
        }

        // Commented out due to redundancy (spawns double)
        // public override void Attack()
        // {
        //     base.Attack();
        //     FireAttack(null);
        // }

        IEnumerator BlinkWarning(MeshRenderer child)
        {
            var sharedWarning = warningAppearance && warningAppearance.Material && _meshRenderers.Contains(child);
            var originalMaterial = child.sharedMaterial;
            var originalLayer = child.gameObject.layer;
            if (sharedWarning)
            {
                _warningProperties ??= new MaterialPropertyBlock();
                _warningStartedAt = Time.time;
                _warningDimmed = false;
                child.sharedMaterial = warningAppearance.Material;
                child.gameObject.layer = LayerMask.NameToLayer("PixelWorldVFX");
            }

            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(windUpTime * 0.15f);
                if (sharedWarning) _warningDimmed = true;
                else child.material.color = _matColorTranslucent;
                yield return new WaitForSeconds(windUpTime * 0.15f);
                if (sharedWarning) _warningDimmed = false;
                else child.material.color = _matColor;
            }
            yield return new WaitForSeconds(windUpTime * 0.1f);
            if (sharedWarning)
            {
                child.SetPropertyBlock(null);
                child.sharedMaterial = originalMaterial;
                child.gameObject.layer = originalLayer;
            }
            _alreadyBlinked = true;
            if (bossAttackAnimationId != 0) boss.PlayAnimationTrigger(bossAttackAnimationId);
        }

        protected virtual void RotateAttack()
        {
            transform.rotation *= Quaternion.Euler(0f, _rotateAmount * Time.deltaTime, 0f);
            if (_lingering && _rotationElapsed > lingeringLifeTime * 0.2f)
            {
                _rotationElapsed = 0f;
                GameObject nextLinger = Instantiate(lingerHolder);
                nextLinger.transform.rotation = transform.rotation;
                nextLinger.GetComponent<LingeringEffect>().lifetime = lingeringLifeTime;
                lingerHolder = nextLinger;
            }
        }

        protected virtual void AttackTowardPoint(Vector3 pointOnCircumference) { }
    }
}
