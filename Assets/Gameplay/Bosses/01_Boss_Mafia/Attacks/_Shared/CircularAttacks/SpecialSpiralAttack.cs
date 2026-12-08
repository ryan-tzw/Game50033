using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    public sealed class SpecialSpiralAttack : TargetedBossAttack
    {
        [SerializeField] private MafiaSpiralTuning tuning;
        private static readonly int AnimationFinishedId = Animator.StringToHash("FinishedAttack");

        private MafiaBoss _mafia;
        private MafiaSpiralProjectiles _projectiles;
        private Animator _animator;
        private Vector3 _origin;
        private Vector4 _arena;
        private float _initialAngle, _rotateAt, _interval;
        private double _startedAt;
        private int _emittedWaves, _streams;
        private bool _running, _released;
        private Mesh _warningMesh;
        private MeshRenderer _warning;
        private RotatingTelegraphArrow _directionArrow;
        private MaterialPropertyBlock _warningProperties;
        private Vector3[] _vertices;
        private Vector2[] _laneData;

        internal override float CastDuration => windUpTime + activeTime;
        public override bool CanStart => tuning && tuning.bullet
            && tuning.tracerMaterial && tuning.warningAppearance && boss is MafiaBoss;

        protected override void FireAttack(Player player)
        {
            if (!CanStart || _running) return;

            _mafia = (MafiaBoss)boss;
            _projectiles = _mafia.GetSpiralProjectiles(tuning);
            _origin = boss.transform.position;
            _origin.y = _mafia.FireGroundY;
            _arena = _mafia.GetArenaBounds();
            _streams = Mathf.Clamp(tuning.streams, 1, 12);
            _interval = Mathf.Max(.01f, tuning.shotInterval);
            _initialAngle = 60f * Random.Range(0, 6);
            _rotateAt = Mathf.Max(0f, windUpTime - tuning.rotatingWindup);
            _startedAt = Time.timeAsDouble;
            _emittedWaves = 0;
            _running = true;
            _released = false;
            _animator = boss.GetComponentInChildren<Animator>();
            if (_animator) _animator.SetBool(AnimationFinishedId, false);
            if (bossWindUpAnimationId != 0) boss.PlayAnimationTrigger(bossWindUpAnimationId);
            CreateWarning();
            PresentWarning(0f);
        }

        private new void Update()
        {
            if (!_running) return;
            var age = Time.timeAsDouble - _startedAt;
            if (age < windUpTime)
            {
                PresentWarning((float)age);
                return;
            }
            if (!_released)
            {
                _released = true;
                HideWarning();
                if (bossAttackAnimationId != 0) boss.PlayAnimationTrigger(bossAttackAnimationId);
            }
            EmitThrough(age - windUpTime);
            if (age < CastDuration) PlayReleaseSound();
            else Finish();
        }

        private void EmitThrough(double firingAge)
        {
            if (!_projectiles || !_mafia || _mafia.IsDefeated) return;
            // A late frame catches up at the original emission times and angles.
            for (var emitted = _emittedWaves * (double)_interval;
                emitted <= firingAge && emitted < activeTime;
                emitted = ++_emittedWaves * (double)_interval)
            {
                var age = windUpTime + (float)emitted;
                var origin = _origin + Vector3.up * tuning.projectileHeight;
                for (var arm = 0; arm < _streams; arm++)
                {
                    var direction = DirectionAt(age, arm);
                    _projectiles.Launch(origin, direction, _startedAt + windUpTime + emitted,
                        DistanceToWall(direction), _attackDamage);
                }
            }
        }

        private Vector3 DirectionAt(float age, int arm)
        {
            var degrees = _initialAngle + Mathf.Max(0f, age - _rotateAt) * tuning.rotationSpeed + arm * 360f / _streams;
            var radians = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        private float DistanceToWall(Vector3 direction)
        {
            var x = Mathf.Abs(direction.x) < .0001f ? float.PositiveInfinity
                : ((direction.x > 0f ? _arena.z : _arena.x) - _origin.x) / direction.x;
            var z = Mathf.Abs(direction.z) < .0001f ? float.PositiveInfinity
                : ((direction.z > 0f ? _arena.w : _arena.y) - _origin.z) / direction.z;
            return Mathf.Max(0f, Mathf.Min(x, z));
        }

        private void CreateWarning()
        {
            var visual = new GameObject("Spiral tracer warning") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            visual.transform.SetParent(transform, false);
            visual.transform.SetPositionAndRotation(_origin + Vector3.up * .035f, Quaternion.identity);
            _warningMesh = new Mesh { name = "Spiral tracer lanes" };
            _warningMesh.MarkDynamic();
            _vertices = new Vector3[_streams * 4];
            _laneData = new Vector2[_vertices.Length];
            var uv = new Vector2[_vertices.Length];
            var indices = new int[_streams * 6];
            for (var arm = 0; arm < _streams; arm++)
            {
                var vertex = arm * 4;
                var index = arm * 6;
                uv[vertex] = Vector2.zero;
                uv[vertex + 1] = Vector2.up;
                uv[vertex + 2] = Vector2.right;
                uv[vertex + 3] = Vector2.one;
                indices[index] = vertex;
                indices[index + 1] = vertex + 2;
                indices[index + 2] = vertex + 1;
                indices[index + 3] = vertex + 1;
                indices[index + 4] = vertex + 2;
                indices[index + 5] = vertex + 3;
            }
            _warningMesh.vertices = _vertices;
            _warningMesh.uv = uv;
            _warningMesh.triangles = indices;
            visual.AddComponent<MeshFilter>().sharedMesh = _warningMesh;
            _warning = visual.AddComponent<MeshRenderer>();
            _warning.sharedMaterial = tuning.tracerMaterial;
            _warning.shadowCastingMode = ShadowCastingMode.Off;
            _warning.receiveShadows = false;
            _warningProperties = new MaterialPropertyBlock();
            if (tuning.rotationSpeed != 0f && tuning.warningAppearance.RotatingArrowMaterial)
                _directionArrow = new RotatingTelegraphArrow(visual.transform, tuning.warningAppearance.RotatingArrowMaterial);
        }

        private void PresentWarning(float age)
        {
            for (var arm = 0; arm < _streams; arm++)
            {
                var direction = DirectionAt(age, arm);
                var side = Vector3.Cross(Vector3.up, direction) * (tuning.laneWidth * .5f);
                var length = DistanceToWall(direction);
                var end = direction * length;
                var vertex = arm * 4;
                _vertices[vertex] = -side;
                _vertices[vertex + 1] = side;
                _vertices[vertex + 2] = end - side;
                _vertices[vertex + 3] = end + side;
                var lane = new Vector2(length, arm / (float)_streams);
                for (var corner = 0; corner < 4; corner++) _laneData[vertex + corner] = lane;
            }
            _warningMesh.vertices = _vertices;
            _warningMesh.uv2 = _laneData;
            _warningMesh.RecalculateBounds();
            _warningProperties.SetVector("_TelegraphColor", tuning.warningAppearance.Pulse(age));
            _warningProperties.SetVector("_Tracer", new Vector4(age, tuning.tracersPerLane, tuning.tracerLength, tuning.tracerSpeed));
            _warning.SetPropertyBlock(_warningProperties);
            var angle = _initialAngle + Mathf.Sign(tuning.rotationSpeed) * Mathf.InverseLerp(0f, windUpTime, age) * 360f;
            _directionArrow?.Present(_origin + Vector3.up * .02f, angle, 1.4f,
                tuning.rotationSpeed, tuning.warningAppearance.Pulse(age));
        }

        private void HideWarning()
        {
            if (_warning) _warning.gameObject.SetActive(false);
        }

        private void Finish()
        {
            _running = false;
            if (_animator) _animator.SetBool(AnimationFinishedId, true);
        }

        public override void Cancel()
        {
            if (_running && _released && Time.timeAsDouble >= _startedAt + CastDuration) EmitThrough(activeTime);
            HideWarning();
            if (_warning) Destroy(_warning.gameObject);
            if (_warningMesh) Destroy(_warningMesh);
            _warning = null;
            _directionArrow = null;
            _warningMesh = null;
            if (_running) Finish();
            base.Cancel();
        }
    }
}
