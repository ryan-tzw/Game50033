namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Fades the lobby house to see-through while a player is at its door or inside, I think it can be improved but for now i have no time T^T
    /// </summary>
    public sealed class HouseCutaway : MonoBehaviour
    {
        [SerializeField] private LobbyManager lobby;
        [SerializeField] private LobbyTuning tuning;
        [Tooltip("Root of the house model, every renderer under it is faded.")]
        [SerializeField] private Transform house;

        private Renderer[] _renderers;
        private Material[][] _opaque;
        private Material[][] _fade;
        private float[][] _baseAlpha;
        private float _alpha = 1f;
        private bool _fading;

        private void Awake()
        {
            if (house == null) return;
            _renderers = house.GetComponentsInChildren<Renderer>(true);
            _opaque = new Material[_renderers.Length][];
            for (var i = 0; i < _renderers.Length; i++) _opaque[i] = _renderers[i].sharedMaterials;
        }

        private void OnDisable() => ExitFade();

        private void OnDestroy() => DestroyFadeMaterials();

        private void Update()
        {
            if (_renderers == null || lobby == null || tuning == null) return;
            var settings = tuning.houseCutaway;

            var target = PlayerNearby(settings.revealRadius) ? settings.fadedAlpha : 1f;
            var step = (1f - settings.fadedAlpha) / Mathf.Max(0.01f, settings.fadeSeconds) * Time.deltaTime;
            _alpha = Mathf.MoveTowards(_alpha, target, step);

            if (_alpha >= 1f)
            {
                ExitFade();
                return;
            }

            if (!_fading) EnterFade();
            ApplyAlpha();
        }

        private bool PlayerNearby(float radius)
        {
            var centre = transform.position;
            foreach (var player in lobby.Players)
            {
                if (player == null) continue;
                var offset = player.transform.position - centre;
                offset.y = 0f;
                if (offset.sqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        private void EnterFade()
        {
            if (_fade == null) BuildFadeMaterials();
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].sharedMaterials = _fade[i];
            _fading = true;
        }

        private void ExitFade()
        {
            _alpha = Mathf.Max(_alpha, 1f);
            if (!_fading || _renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].sharedMaterials = _opaque[i];
            _fading = false;
        }

        // the house is opaque, fading uses transparent copies so the opaque look is untouched when nobody is near.
        private void BuildFadeMaterials()
        {
            _fade = new Material[_renderers.Length][];
            _baseAlpha = new float[_renderers.Length][];
            for (var i = 0; i < _renderers.Length; i++)
            {
                var source = _opaque[i];
                _fade[i] = new Material[source.Length];
                _baseAlpha[i] = new float[source.Length];
                for (var m = 0; m < source.Length; m++)
                {
                    var copy = new Material(source[m]) { name = source[m].name + " (cutaway)" };
                    MakeTransparent(copy);
                    _fade[i][m] = copy;
                    _baseAlpha[i][m] = copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor").a : 1f;
                }
            }
        }

        private void ApplyAlpha()
        {
            for (var i = 0; i < _fade.Length; i++)
            {
                for (var m = 0; m < _fade[i].Length; m++)
                {
                    var material = _fade[i][m];
                    if (!material.HasProperty("_BaseColor")) continue;
                    var color = material.GetColor("_BaseColor");
                    color.a = _baseAlpha[i][m] * _alpha;
                    material.SetColor("_BaseColor", color);
                }
            }
        }

        private void DestroyFadeMaterials()
        {
            if (_fade == null) return;
            foreach (var set in _fade)
                foreach (var material in set)
                    if (material != null) Destroy(material);
            _fade = null;
        }

        private static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
