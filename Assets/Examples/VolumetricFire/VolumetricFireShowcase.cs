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

        private static readonly string[] Names = { "Campfire", "Molotov Pool", "Directional Jet", "Lingering Trail", "Arena Exterior" };
        private static readonly float[] Sizes = { 3.8f, 4.3f, 5.1f, 5.1f, 9f };
        private VisualElement _toolbar;
        private int _preset;
        private bool _stress;
        private bool _paused;
        private float _yaw = 35f;
        private float _startedAt;
        private bool _extinguishing;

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
            FrameCamera();
        }

        private void Extinguish()
        {
            _extinguishing = true;
            foreach (var preset in presets)
                if (preset.isActiveAndEnabled) preset.Extinguish();
        }

        private void Update()
        {
            var age = Time.time - _startedAt;
            if (_preset == 4 && !_extinguishing)
            {
                var front = Mathf.SmoothStep(7f, 2.9f, Mathf.InverseLerp(1.6f, 4.6f, age));
                presets[4].SetShape(VolumetricFireVolume.Shape.Exterior, 7f, safeRadius: front);
            }
            if (!_stress && !_extinguishing && (_preset == 1 && age >= 4.5f
                || _preset == 2 && age >= 4.2f || _preset == 3 && age >= 7f))
                Extinguish();
        }

        private void FrameCamera()
        {
            var target = Vector3.up * 0.55f;
            if (_preset is 2 or 3) target += Vector3.forward * 2.5f;
            var rotation = Quaternion.Euler(45f, _yaw, 0f);
            previewCamera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * 18f, rotation);
            previewCamera.orthographicSize = Sizes[_preset];
        }

        private void OnDisable()
        {
            _toolbar?.RemoveFromHierarchy();
            if (_paused) Time.timeScale = 1f;
        }
    }
}
