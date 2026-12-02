using System.Collections;
using UnityEngine;

namespace Game50033
{
    public sealed class Boss3ArenaDoorway : MonoBehaviour
    {
        [SerializeField] private Transform panel;
        [SerializeField, Min(0f)] private float animationDuration = 0.6f;
        [SerializeField] private Vector3 openPosition;
        [SerializeField] private Vector3 closedPosition;
        [SerializeField] private bool startsOpen;
        [SerializeField] private Boss3Tuning tuning;

        private Coroutine _animation;
        private ParticleSystem _dust;
        private Mesh _puffMesh;
        private readonly System.Random _dustRandom = new();

        internal bool IsMoving => _animation != null;

        private void Awake() => SetPose(startsOpen);

        public void Open() => Move(open: true);
        public void Close() => Move(open: false);

        private void Move(bool open)
        {
            if (!panel) return;
            if (_animation != null)
            {
                StopCoroutine(_animation);
                _animation = null;
            }

            var destination = open ? openPosition : closedPosition;
            var duration = !open && tuning ? tuning.doorCloseDuration : animationDuration;
            if (!Application.isPlaying || !isActiveAndEnabled || duration <= 0f
                || panel.localPosition == destination)
            {
                SetPose(open);
                return;
            }
            _animation = StartCoroutine(Animate(open, destination, duration));
        }

        private IEnumerator Animate(bool open, Vector3 destination, float duration)
        {
            var from = panel.localPosition;
            panel.gameObject.SetActive(true);
            var elapsed = 0f;
            var lowerBurst = !open && (from - openPosition).sqrMagnitude < 0.0025f;
            while (elapsed < duration)
            {
                var progress = elapsed / duration;
                var travel = !open && tuning && tuning.doorCloseCurve != null
                    ? tuning.doorCloseCurve.Evaluate(progress) : Mathf.SmoothStep(0f, 1f, progress);
                panel.localPosition = Vector3.Lerp(from, destination, travel);
                if (lowerBurst && travel >= 0.12f)
                {
                    EmitDust(atTop: false);
                    lowerBurst = false;
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
            SetPose(open);
            if (!open) EmitDust(atTop: true);
            _animation = null;
        }

        private void EmitDust(bool atTop)
        {
            if (!tuning || !tuning.dashDustMaterial) return;
            var burst = atTop ? tuning.doorSeamDust : tuning.doorFloorDust;
            if (burst.countPerSide <= 0 || burst.sizeMultiplier <= 0f) return;
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            var filter = panel.GetComponentInChildren<MeshFilter>();
            if (layer < 0 || !filter || !filter.sharedMesh) return;
            if (!_dust) CreateDust(layer);

            var bounds = filter.sharedMesh.bounds;
            var halfWidth = filter.transform.TransformVector(Vector3.right * bounds.extents.x).magnitude;
            var height = atTop ? closedPosition.y - openPosition.y - 0.05f : 0.07f;
            var frame = transform.Find("Frame");
            var frameFilter = frame ? frame.GetComponent<MeshFilter>() : null;
            // Spawn at the outside lip so the thick frame doesn't hide the rear puff burst.
            var rearDepth = frameFilter && frameFilter.sharedMesh
                ? frame.localPosition.z + frameFilter.sharedMesh.bounds.min.z * frame.localScale.z : 0f;
            for (var face = -1; face <= 1; face += 2)
            {
                var origin = transform.TransformPoint(new Vector3(0f, height, face > 0 ? 0.11f : rearDepth - 0.11f));
                for (var i = 0; i < burst.countPerSide; i++)
                {
                    var side = (i + 0.2f + 0.6f * (float)_dustRandom.NextDouble()) / burst.countPerSide * 2f - 1f;
                    var sample = (float)_dustRandom.NextDouble();
                    var speedVariation = Mathf.Lerp(0.6f, 1.4f, sample);
                    var particle = new ParticleSystem.EmitParams
                    {
                        position = origin + transform.right * (side * halfWidth * 0.88f),
                        velocity = (transform.forward * (face * burst.outwardSpeed)
                            + transform.right * (side * burst.sidewaysSpeed)
                            + Vector3.up * burst.verticalSpeed) * speedVariation,
                        startLifetime = tuning.doorDustLifetime * Mathf.Lerp(0.75f, 1.25f, sample),
                        startSize = Mathf.Lerp(0.11f, 0.25f, sample) * burst.sizeMultiplier,
                        startColor = tuning.doorDustColor,
                        rotation = sample * 360f
                    };
                    _dust.Emit(particle, 1);
                }
            }
        }

        private void CreateDust(int layer)
        {
            var effect = new GameObject("Door Impact Dust") { layer = layer };
            effect.SetActive(false);
            effect.transform.SetParent(transform, false);
            _dust = effect.AddComponent<ParticleSystem>();
            var main = _dust.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _dust.emission;
            emission.enabled = false;
            var shape = _dust.shape;
            shape.enabled = false;

            var size = _dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.4f));
            var fade = _dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.62f, 0.33f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            // a small irregular silhouette keeps the puffs readable through the pixel-world pass.
            _puffMesh = new Mesh { name = "Door Dust Puff" };
            _puffMesh.vertices = new[]
            {
                Vector3.zero, new Vector3(-0.5f, -0.12f), new Vector3(-0.28f, 0.31f), new Vector3(0.12f, 0.45f),
                new Vector3(0.47f, 0.16f), new Vector3(0.42f, -0.29f), new Vector3(-0.17f, -0.41f)
            };
            _puffMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 1 };
            var renderer = _dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = _puffMesh;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sharedMaterial = tuning.dashDustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            effect.SetActive(true);
            _dust.Play();
        }

        private void SetPose(bool open)
        {
            if (!panel) return;
            panel.localPosition = open ? openPosition : closedPosition;
            panel.gameObject.SetActive(!open);
        }

        private void OnDisable()
        {
            if (_animation != null) StopCoroutine(_animation);
            _animation = null;
            if (_dust) _dust.Clear();
        }

        private void OnDestroy()
        {
            if (_puffMesh) Destroy(_puffMesh);
        }
    }
}
