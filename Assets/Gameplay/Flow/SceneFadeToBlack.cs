namespace Game50033
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UIElements;

    /// <summary>
    /// Temporary topmost black screen: fades in over the current scene, then stays up through the next single
    /// scene load until that scene has drawn its first frames. For a destination that starts on black itself.
    /// </summary>
    internal sealed class SceneFadeToBlack : MonoBehaviour
    {
        private PanelSettings _settings;
        private VisualElement _black;

        internal bool IsBlack { get; private set; }

        internal static SceneFadeToBlack Play(PanelSettings template, float seconds)
        {
            var host = new GameObject("Scene fade to black");
            host.SetActive(false);
            DontDestroyOnLoad(host);
            var fade = host.AddComponent<SceneFadeToBlack>();
            fade._settings = Instantiate(template);
            fade._settings.sortingOrder = 10000;
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = fade._settings;
            host.SetActive(true);

            fade._black = document.rootVisualElement;
            fade._black.StretchToParentSize();
            fade._black.pickingMode = PickingMode.Ignore;
            fade._black.style.backgroundColor = Color.black;
            fade._black.style.opacity = 0f;
            fade.StartCoroutine(fade.FadeIn(seconds));
            return fade;
        }

        internal void Remove() => Destroy(gameObject);

        private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

        private void OnDestroy()
        {
            if (_settings != null) Destroy(_settings);
        }

        private IEnumerator FadeIn(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                _black.style.opacity = t / seconds;
                yield return null;
            }
            _black.style.opacity = 1f;
            IsBlack = true;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) StartCoroutine(RemoveAfterFirstFrames());
        }

        // the destination's Start handlers and UI documents get a couple of frames to put up their own black.
        private IEnumerator RemoveAfterFirstFrames()
        {
            yield return null;
            yield return null;
            Remove();
        }
    }
}
