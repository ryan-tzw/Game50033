namespace Game50033
{
    using UnityEngine;

    public sealed class ElectricKnifeProjectile : MonoBehaviour
    {
        private static readonly int SpriteRotationId = Shader.PropertyToID("_SpriteRotation");
        private static readonly int SpriteFlatDepthId = Shader.PropertyToID("_SpriteFlatDepth");
        internal const float ThrowHandHeight = 1.35f;
        private const float AuthoredBladeAngle = -68f;

        [SerializeField] private SpriteRenderer blade;
        [SerializeField] private Material lightningMaterial;

        private MaterialPropertyBlock _properties;
        private MeshFilter _landingMarker;
        private KunaiConductiveVFX _field;
        private Boss3Controller _owner;
        private Vector3 _origin;
        private Vector3 _landing;
        private Vector3 _direction;
        private float _length;
        private float _distance;
        private float _speed;
        private float _releaseHeight;
        private float _impactRadius;
        private bool _embeddedFlipX;
        private bool _embedded;
        private bool _returning;

        internal bool IsEmbedded => _embedded;
        internal Vector3 TetherPoint => blade ? blade.transform.position : transform.position;

        internal void SetConducting(bool conducting)
        {
            if (_field) _field.SetConducting(_embedded && conducting);
        }

        internal void SurgeField()
        {
            if (_embedded && _field) _field.Surge();
        }

        internal void Launch(Boss3Controller owner, Vector3 origin, Vector3 landing, float speed, float releaseHeight,
            float impactRadius, MeshFilter marker)
        {
            _owner = owner;
            _origin = origin;
            _landing = landing;
            var offset = landing - origin;
            var horizontalDistance = offset.magnitude;
            _direction = horizontalDistance > 0.0001f ? offset / horizontalDistance : Vector3.forward;
            _length = Mathf.Sqrt(horizontalDistance * horizontalDistance + releaseHeight * releaseHeight);
            _distance = 0f;
            _speed = speed;
            _releaseHeight = releaseHeight;
            _embedded = false;
            _returning = false;
            _impactRadius = impactRadius;
            _landingMarker = marker;
            _landingMarker.transform.SetParent(null, true);

            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(_direction));
            SetFlightPose(offset - Vector3.up * _releaseHeight, _releaseHeight);
            gameObject.SetActive(true);
        }

        internal void BeginRecall(Vector3 destination)
        {
            _embedded = false;
            _returning = true;
            if (_field) _field.gameObject.SetActive(false);
            var direction = destination - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.000001f) transform.rotation = Quaternion.LookRotation(direction);
            SetFlightPose(direction, 0.18f);
        }

        private void SetFlightPose(Vector3 flight, float height)
        {
            _properties ??= new MaterialPropertyBlock();
            blade.transform.localPosition = Vector3.up * height;
            blade.transform.localRotation = Quaternion.identity;
            blade.flipX = false;
            var camera = Camera.main;
            var view = camera ? camera.transform : null;
            var screenX = view ? Vector3.Dot(flight, view.right) : flight.x;
            var screenY = view ? Vector3.Dot(flight, view.up) : flight.y;
            var flightAngle = Mathf.Atan2(screenY, screenX) * Mathf.Rad2Deg;
            _embeddedFlipX = screenX < 0f;
            _properties.Clear();
            _properties.SetFloat(SpriteFlatDepthId, 2f);
            _properties.SetFloat(SpriteRotationId, flightAngle - AuthoredBladeAngle);
            blade.SetPropertyBlock(_properties);
        }

        private void FixedUpdate()
        {
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _embedded || _returning) return;

            var tuning = _owner.Tuning;
            _distance = Mathf.Min(_length, _distance + _speed * Time.fixedDeltaTime);
            var progress = _length > 0f ? _distance / _length : 1f;
            transform.position = Vector3.Lerp(_origin, _landing, progress);
            if (progress < 1f)
            {
                blade.transform.localPosition = Vector3.up * (_releaseHeight * (1f - progress));
                return;
            }

            _embedded = true;
            _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.knifeLanding);
            ClearLandingMarker();

            var targets = _owner.Targets;
            for (var i = targets.Count - 1; i >= 0; i--)
            {
                if (i >= targets.Count) continue;
                var player = targets[i];
                if (!player || !player.isActiveAndEnabled || player.Health.IsDowned
                    || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var playerRadius);
                bottom.y = _landing.y;
                var fromImpact = bottom - _landing;
                var blastReach = _impactRadius + playerRadius;
                if (fromImpact.sqrMagnitude <= blastReach * blastReach)
                    player.Health.TryTakeDamage(tuning.knifeBlastDamage, -fromImpact.normalized, _owner);
                if (!_embedded) return;
            }

            // the blade's pivot is at the tip. plant it on the floor below the raised landing marker.
            blade.transform.SetPositionAndRotation(
                new Vector3(_landing.x, _owner.ArenaGroundY, _landing.z), Quaternion.identity);
            // the upright mesh and the billboard use the same flip, so the shadow follows the blade.
            blade.flipX = _embeddedFlipX;
            _properties.Clear();
            _properties.SetFloat(SpriteFlatDepthId, 2f);
            blade.SetPropertyBlock(_properties);

            ShowEmbeddedField(tuning);
            _owner.PlayElectricalImpact(_landing, lightningMaterial, tuning.knifeImpact, _impactRadius);
            _owner.KnifeEmbedded();
        }

        private void ShowEmbeddedField(Boss3Tuning tuning)
        {
            if (!lightningMaterial) return;
            if (!_field)
            {
                var field = new GameObject("Kunai Electrical Field") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                field.transform.SetParent(blade.transform, false);
                _field = field.AddComponent<KunaiConductiveVFX>();
                _field.Build(lightningMaterial, tuning);
            }
            _field.ResetField(blade);
            _field.gameObject.SetActive(true);
        }

        private void ClearLandingMarker()
        {
            if (!_landingMarker) return;
            _landingMarker.gameObject.SetActive(false);
            Destroy(_landingMarker.sharedMesh);
            Destroy(_landingMarker.gameObject);
            _landingMarker = null;
        }

        private void OnDisable()
        {
            _embedded = false;
            _returning = false;
            if (_field) _field.gameObject.SetActive(false);
            ClearLandingMarker();
        }
    }
}
