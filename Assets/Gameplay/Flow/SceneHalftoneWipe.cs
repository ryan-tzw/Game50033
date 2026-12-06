namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UIElements;

    /// <summary>Temporary topmost UI document covering a single GameManager scene load.</summary>
    internal sealed class SceneHalftoneWipe : MonoBehaviour
    {
        private CrescendoTransitionTuning _tuning;
        private PanelSettings _settings;
        private CrescendoInkFilter _filter;
        private VisualElement _ink;
        private Action<bool> _finished;

        internal static bool CanPlay(CrescendoTransitionTuning tuning) =>
            tuning != null && tuning.inkMaterial != null && tuning.scenePanelSettings != null;

        internal static void Play(string scene, CrescendoTransitionTuning tuning, Action<bool> finished)
        {
            var host = new GameObject("Scene halftone wipe");
            host.SetActive(false);
            DontDestroyOnLoad(host);
            var wipe = host.AddComponent<SceneHalftoneWipe>();
            wipe._tuning = tuning;
            wipe._finished = finished;
            wipe._settings = Instantiate(tuning.scenePanelSettings);
            wipe._settings.sortingOrder = 10000;
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = wipe._settings;
            host.SetActive(true);

            wipe._ink = document.rootVisualElement;
            wipe._ink.StretchToParentSize();
            wipe._ink.pickingMode = PickingMode.Position;
            wipe._ink.focusable = true;
            wipe._ink.RegisterCallback<NavigationMoveEvent>(Eat);
            wipe._ink.RegisterCallback<NavigationSubmitEvent>(Eat);
            wipe._ink.RegisterCallback<NavigationCancelEvent>(Eat);
            wipe._ink.RegisterCallback<KeyDownEvent>(Eat);
            wipe._ink.style.backgroundColor = new Color(tuning.sceneInk.r, tuning.sceneInk.g, tuning.sceneInk.b);
            wipe._filter = new CrescendoInkFilter(wipe._ink, tuning, scene: true);
            wipe.StartCoroutine(wipe.Run(scene));
        }

        private static void Eat(EventBase evt) => evt.StopImmediatePropagation();

        private IEnumerator Run(string scene)
        {
            _ink.Focus();
            yield return Animate(0f, 1f, _tuning.cover);

            // Draw one fully inked frame before activation can replace the source scene.
            _filter.Dispose();
            _filter = null;
            yield return null;

            AsyncOperation load = null;
            try
            {
                load = SceneManager.LoadSceneAsync(scene);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            if (load != null)
            {
                yield return load;
                // Give the destination's Start handlers and UI documents a frame to initialize.
                yield return null;
            }

            _ink.Focus();
            _filter = new CrescendoInkFilter(_ink, _tuning, scene: true) { Progress = 1f, ReverseDirection = true };
            yield return Animate(1f, 0f, _tuning.reveal);
            _ink.style.display = DisplayStyle.None;
            Complete(load != null);
            Destroy(gameObject);
        }

        private IEnumerator Animate(float from, float to, float duration)
        {
            var start = Time.unscaledTime;
            for (var elapsed = 0f; elapsed < duration; elapsed = Time.unscaledTime - start)
            {
                var linear = elapsed / duration;
                var coverage = from < to ? linear : 1f - linear;
                _filter.Progress = Mathf.Clamp01(_tuning.sceneEase.Evaluate(coverage));
                yield return null;
            }
            _filter.Progress = to;
        }

        private void Complete(bool loaded)
        {
            var finished = _finished;
            _finished = null;
            finished?.Invoke(loaded);
        }

        private void OnDestroy()
        {
            _filter?.Dispose();
            if (_settings != null) Destroy(_settings);
            Complete(false);
        }
    }
}
