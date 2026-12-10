namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Player), typeof(PlayerMovement), typeof(CharacterController))]
    public sealed class PlayerDustVFX : MonoBehaviour
    {
        [SerializeField] private PlayerDustTuning tuning;

        private const int ParticleBudget = 64;
        private static readonly List<ParticleSystemVertexStream> BillboardStreams = new()
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent,
            ParticleSystemVertexStream.StableRandomX,
        };

        private readonly System.Random _random = new();
        private PlayerMovement _movement;
        private PlayerHealth _health;
        private CharacterController _controller;
        private ParticleSystem _particles;
        private float _walkCredit;
        private float _dodgeCredit;

        private Vector3 Feet => transform.TransformPoint(_controller.center - Vector3.up * (_controller.height * .5f))
            + Vector3.up * tuning.heightAboveFeet;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _health = GetComponent<PlayerHealth>();
            _controller = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            if (tuning == null || tuning.material == null) return;

            _movement.GroundDistanceWalked += Walked;
            _movement.DodgeStarted += DodgeStarted;
            _movement.DodgeGroundTravelled += DodgeTravelled;
            _movement.DodgeEnded += DodgeEnded;
            _health.Downed += Clear;
            _health.HealthReset += Clear;
            SceneManager.activeSceneChanged += SceneChanged;
            if (_particles != null) _particles.Play();
        }

        private void OnDisable()
        {
            _movement.GroundDistanceWalked -= Walked;
            _movement.DodgeStarted -= DodgeStarted;
            _movement.DodgeGroundTravelled -= DodgeTravelled;
            _movement.DodgeEnded -= DodgeEnded;
            _health.Downed -= Clear;
            _health.HealthReset -= Clear;
            SceneManager.activeSceneChanged -= SceneChanged;
            Clear();
        }

        private void SceneChanged(Scene previous, Scene next) => Clear();

        private void Clear()
        {
            _walkCredit = _dodgeCredit = 0f;
            if (_particles != null) _particles.Clear();
        }

        private void Walked(float distance)
        {
            if (!tuning.walkingEnabled || _health.IsDowned) return;
            var direction = Vector3.ProjectOnPlane(_controller.velocity, Vector3.up).normalized;
            EmitAlongTravel(direction * distance, tuning.walkingRate, _movement.BaseWalkSpeed, 1f, ref _walkCredit);
        }

        private void DodgeStarted(Vector3 direction)
        {
            _walkCredit = _dodgeCredit = 0f;
            if (!tuning.dodgeEnabled || _health.IsDowned || !_controller.isGrounded) return;

            var side = Vector3.Cross(Vector3.up, direction);
            var origin = Feet - direction * (tuning.dodgeBurstArcRadius * .2f)
                + Vector3.up * tuning.heightAboveFeet;
            var count = Mathf.Min(tuning.dodgeBurstCount, ParticleBudget);
            for (var i = 0; i < count; i++)
            {
                // Jitter each arc segment so the puffs overlap in uneven clusters.
                var segment = (i + Sample(.15f, .85f)) / count - .5f;
                var angle = segment * tuning.dodgeBurstArcAngle * Mathf.Deg2Rad;
                var lateral = Mathf.Sin(angle);
                var outward = -direction * Mathf.Cos(angle) + side * lateral;
                var position = origin + outward * (tuning.dodgeBurstArcRadius * Sample(.72f, 1.22f));
                var velocity = -direction * (tuning.dodgeBurstBackwardSpeed * Sample(.65f, 1.15f))
                    + side * (tuning.lateralSpeed * (lateral + Sample(-.3f, .3f)))
                    + Vector3.up * (tuning.riseSpeed * Sample(.8f, 1.6f));
                EmitPuff(position, velocity, tuning.dodgeBurstSizeMultiplier, tuning.dodgeBurstLifetime,
                    tuning.dodgeBurstOpacity * Sample(.75f, 1f), tuning.dodgeBurstVerticalScale, Sample(-15f, 15f));
            }
        }

        private void DodgeTravelled(Vector3 travel)
        {
            if (!tuning.dodgeEnabled || _health.IsDowned) return;
            EmitAlongTravel(travel, tuning.dodgeTrailRate, _movement.AverageDodgeSpeed,
                tuning.dodgeTrailSizeMultiplier, ref _dodgeCredit);
        }

        private void DodgeEnded(bool completed) => _dodgeCredit = 0f;

        private void EmitAlongTravel(Vector3 travel, float rate, float referenceSpeed, float size, ref float credit)
        {
            var distance = travel.magnitude;
            if (distance < .0001f || rate <= 0f || referenceSpeed <= 0f) return;

            var gained = distance * rate / referenceSpeed;
            var total = credit + gained;
            var count = Mathf.Min(Mathf.FloorToInt(total), ParticleBudget);
            var direction = travel / distance;
            var start = Feet - travel;
            for (var i = 0; i < count; i++)
                Emit(start + travel * ((i + 1f - credit) / gained), direction, size);

            credit = total - Mathf.Floor(total);
        }

        private void Emit(Vector3 feet, Vector3 direction, float sizeMultiplier)
        {
            var side = Vector3.Cross(Vector3.up, direction);
            var position = feet + tuning.spawnSpread * (side * Sample(-1f, 1f) + direction * Sample(-1f, 1f));
            var velocity = -direction * (tuning.backwardSpeed * Sample(.4f, 1.25f))
                + side * (tuning.lateralSpeed * Sample(-1f, 1f)) + Vector3.up * (tuning.riseSpeed * Sample(.55f, 1.2f));
            EmitPuff(position, velocity, sizeMultiplier, tuning.lifetime, tuning.opacity, 1f, Sample(0f, 360f));
        }

        private void EmitPuff(Vector3 position, Vector3 velocity, float sizeMultiplier, float lifetime,
            float opacity, float verticalScale, float rotation)
        {
            if (_particles == null) CreateSystem();

            var size = tuning.size * sizeMultiplier * Sample(tuning.sizeVariation.x, tuning.sizeVariation.y);
            var color = tuning.color;
            color.a *= opacity;
            _particles.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize3D = new Vector3(size, size * verticalScale, size),
                startLifetime = lifetime * Sample(tuning.lifetimeVariation.x, tuning.lifetimeVariation.y),
                startColor = color,
                rotation = rotation,
            }, 1);
        }

        private float Sample(float minimum, float maximum) => Mathf.Lerp(minimum, maximum, (float)_random.NextDouble());

        private void CreateSystem()
        {
            var host = new GameObject("Player Dust") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            host.transform.SetParent(transform, false);
            _particles = host.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startSize3D = true;
            main.maxParticles = ParticleBudget;
            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;

            var limit = _particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = float.MaxValue;
            limit.drag = tuning.drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = tuning.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.SetActiveVertexStreams(BillboardStreams);
            _particles.Play();
        }

        private void OnDestroy()
        {
            if (_particles != null) Destroy(_particles.gameObject);
        }
    }
}
