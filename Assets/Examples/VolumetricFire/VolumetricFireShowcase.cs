namespace Game50033.Examples
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [RequireComponent(typeof(UIDocument))]
    public sealed class VolumetricFireShowcase : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        [SerializeField] private VolumetricFireVolume[] presets;
        [SerializeField] private GameObject occluders;
        [SerializeField] private MafiaFireTuning mafiaFire;

        private static readonly string[] Names = { "Campfire", "Molotov Pool", "Propagating Jets", "Inspect Trail", "Closing Ring" };
        private static readonly float[] Sizes = { 3.8f, 4.3f, 9f, 9f, 9f };
        private VisualElement _toolbar;
        private int _preset;
        private bool _stress;
        private bool _paused;
        private float _yaw = 35f;
        private float _startedAt;
        private bool _extinguishing;
        private MafiaFireBoundary _sweepBoundary, _trailBoundary, _ringBoundary, _safeOutline;
        private VolumetricFireSweep _sweep, _trailSweep;
        private Vector4 _ringArena;
        private float _ringStart, _ringSafe;

        private void OnEnable()
        {
            _toolbar = new VisualElement();
            _toolbar.style.flexDirection = FlexDirection.Row;
            _toolbar.style.flexWrap = Wrap.Wrap;
            _toolbar.style.marginTop = 12;
            _toolbar.style.marginLeft = 12;
            GetComponent<UIDocument>().rootVisualElement.Add(_toolbar);
            for (var i = 0; i < Names.Length; i++)
            {
                var index = i;
                AddButton(Names[i], () => Select(index));
            }

            AddButton("Overlap", () => Select(4, stress: true));
            AddButton("Replay", () => Select(_preset, _stress));
            AddButton("Extinguish", Extinguish);
            AddButton("Rotate Camera", () => { _yaw += 45f; FrameCamera(); });
            AddButton("Toggle Occluders", () => occluders.SetActive(!occluders.activeSelf));
            var pause = new Button { text = "Pause" };
            pause.clicked += () =>
            {
                _paused = !_paused;
                Time.timeScale = _paused ? 0f : 1f;
                pause.text = _paused ? "Resume" : "Pause";
            };
            _toolbar.Add(pause);
            Select(0);
        }

        private void AddButton(string label, System.Action action) => _toolbar.Add(new Button(action) { text = label });

        private void Select(int index, bool stress = false)
        {
            _preset = index;
            _stress = stress;
            _extinguishing = false;
            _startedAt = Time.time;
            for (var i = 0; i < presets.Length; i++)
            {
                presets[i].gameObject.SetActive(i == index || stress);
                if (presets[i].isActiveAndEnabled) presets[i].Ignite();
            }
            RemoveBoundaries();
            if (mafiaFire) StartMafiaPreviews();
            FrameCamera();
        }

        private void Extinguish()
        {
            _extinguishing = true;
            RemoveBoundaries();
            foreach (var preset in presets)
                if (preset.isActiveAndEnabled) preset.Extinguish();
        }

        private void StartMafiaPreviews()
        {
            if (presets[2].isActiveAndEnabled)
                _sweep = StartSweepPreview(2, 4f, 0f, out _sweepBoundary);
            if (presets[3].isActiveAndEnabled)
                _trailSweep = StartSweepPreview(3, 4f, 0f, out _trailBoundary);
            if (!presets[4].isActiveAndEnabled) return;

            var ring = presets[4];
            var centre = ring.transform.position;
            _ringArena = new Vector4(centre.x - 8.4f, centre.z - 7.1f, centre.x + 8.4f, centre.z + 7.1f);
            _ringStart = new Vector2(8.4f, 7.1f).magnitude;
            _ringSafe = mafiaFire.safeRadius;
            ring.SetShape(VolumetricFireVolume.Shape.ClosingRing, _ringStart);
            ring.SetGroundClip(_ringArena);
            ring.SetReadability(1f, mafiaFire.ringDensity);
            ring.SetRing(_ringStart, _ringSafe, mafiaFire.ringWidth, mafiaFire.ringHeight, mafiaFire.exteriorEmbers,
                0f, mafiaFire.spreadSeconds, 0f, mafiaFire.ringEmission);
            _ringBoundary = new MafiaFireBoundary(mafiaFire, transform, centre, _ringArena, 1, _ringStart, _ringSafe);
            _safeOutline = new MafiaFireBoundary(mafiaFire, transform, centre, _ringArena, 0, _ringSafe);
            _safeOutline.Present(-1f, outlineOnly: true);
            _ringBoundary.Present(0f);
        }

        private VolumetricFireSweep StartSweepPreview(int index, float duration, float angle, out MafiaFireBoundary boundary)
        {
            var preset = presets[index];
            var centre = preset.transform.position;
            var sweep = mafiaFire.CreateSweep(centre, _startedAt + 1f, angle, duration, 11f);
            var arena = new Vector4(centre.x - 8.4f, centre.z - 7.1f, centre.x + 8.4f, centre.z + 7.1f);
            preset.SetShape(VolumetricFireVolume.Shape.Sweep, 11f);
            preset.SetGroundClip(arena);
            preset.SetReadability(1f, mafiaFire.jetDensityScale);
            preset.SetSweep(sweep, index == 3 ? 0f : mafiaFire.jetHeight);
            boundary = new MafiaFireBoundary(mafiaFire, transform, centre, arena, 2, 11f);
            return sweep;
        }

        private void Update()
        {
            if (_extinguishing) return;
            var now = Time.time;
            var age = now - _startedAt;
            _sweepBoundary?.PresentSweep(_sweep, age < 1f ? age : -1f, now);
            _trailBoundary?.PresentSweep(_trailSweep, age < 1f ? age : -1f, now);
            if (_ringBoundary != null)
            {
                var elapsed = age - 2f;
                if (elapsed < 0f) _ringBoundary.Present(age / 2f);
                else
                {
                    var front = Mathf.Lerp(_ringStart, _ringSafe, elapsed / mafiaFire.spreadSeconds);
                    var settled = Mathf.InverseLerp(mafiaFire.spreadSeconds, mafiaFire.spreadSeconds + mafiaFire.settleSeconds, elapsed);
                    presets[4].SetRing(front, _ringSafe, mafiaFire.ringWidth, mafiaFire.ringHeight, mafiaFire.exteriorEmbers,
                        settled, mafiaFire.spreadSeconds, elapsed, mafiaFire.ringEmission);
                    _ringBoundary.Present(-1f, front, scorch: new Vector4(_ringStart, _ringSafe,
                        elapsed / mafiaFire.spreadSeconds, mafiaFire.scorchStrength));
                    if (front <= _ringSafe && _safeOutline != null)
                    {
                        _safeOutline.Remove();
                        _safeOutline = null;
                    }
                }
            }
            if (!_stress && _preset == 1 && age >= 4.5f) Extinguish();
        }

        private void RemoveBoundaries()
        {
            _sweepBoundary?.Remove();
            _trailBoundary?.Remove();
            _ringBoundary?.Remove();
            _safeOutline?.Remove();
            _sweepBoundary = _trailBoundary = _ringBoundary = _safeOutline = null;
        }

        private void FrameCamera()
        {
            var target = Vector3.up * 0.55f;

            var rotation = Quaternion.Euler(45f, _yaw, 0f);
            previewCamera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * 18f, rotation);
            previewCamera.orthographicSize = Sizes[_preset];
        }

        private void OnDisable()
        {
            RemoveBoundaries();
            _toolbar?.RemoveFromHierarchy();
            if (_paused) Time.timeScale = 1f;
        }
    }
}
