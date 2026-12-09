namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Fades the lobby house while a player is inside either authored cutaway footprint.
    /// </summary>
    public sealed class HouseCutaway : MonoBehaviour
    {
        [SerializeField] private LobbyManager lobby;
        [SerializeField] private LobbyTuning tuning;
        [Tooltip("Root of the house model, every renderer under it is faded.")]
        [SerializeField] private Transform house;
        [Tooltip("House footprint. Its transform scale sets the width and depth along local X and Z.")]
        [SerializeField] private Transform houseFootprint;
        [Tooltip("Round steps footprint. Use matching X and Z scales for a circle.")]
        [SerializeField] private Transform stepsFootprint;

        private Renderer[] _renderers;
        private int[] _opaqueLayers;
        private int _fadeLayer;
        private Material[][] _opaque;
        private Material[][] _fade;
        private float[][] _baseAlpha;
        private float _alpha = 1f;
        private bool _fading;

        private void Awake()
        {
            if (house == null) return;
            _renderers = house.GetComponentsInChildren<Renderer>(true);
            _fadeLayer = LayerMask.NameToLayer("PixelWorldVFX");
            _opaqueLayers = new int[_renderers.Length];
            _opaque = new Material[_renderers.Length][];
            for (var i = 0; i < _renderers.Length; i++)
            {
                _opaqueLayers[i] = _renderers[i].gameObject.layer;
                _opaque[i] = _renderers[i].sharedMaterials;
            }
        }

        private void OnDisable() => ExitFade();

        private void OnDestroy() => DestroyFadeMaterials();

        private void Update()
        {
            if (_renderers == null || lobby == null || tuning == null) return;
            var settings = tuning.houseCutaway;

            var target = HasPlayerInside() ? settings.fadedAlpha : 1f;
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

        private bool HasPlayerInside()
        {
            foreach (var player in lobby.Players)
            {
                if (player == null) continue;
                var position = player.transform.position;
                if (Contains(houseFootprint, position) || Contains(stepsFootprint, position, round: true)) return true;
            }
            return false;
        }

        private static bool Contains(Transform footprint, Vector3 position, bool round = false)
        {
            if (footprint == null || !footprint.gameObject.activeInHierarchy) return false;
            var local = footprint.InverseTransformPoint(position);
            if (round) return local.x * local.x + local.z * local.z <= .25f;
            return Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.z) <= .5f;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (UnityEditor.Selection.Contains(gameObject))
            {
                DrawFootprint(houseFootprint, Color.cyan);
                DrawFootprint(stepsFootprint, Color.yellow, round: true);
                return;
            }
            if (houseFootprint != null && UnityEditor.Selection.Contains(houseFootprint.gameObject))
                DrawFootprint(houseFootprint, Color.cyan);
            if (stepsFootprint != null && UnityEditor.Selection.Contains(stepsFootprint.gameObject))
                DrawFootprint(stepsFootprint, Color.yellow, round: true);
        }

        private static void DrawFootprint(Transform footprint, Color color, bool round = false)
        {
            if (footprint == null) return;
            using var scope = new UnityEditor.Handles.DrawingScope(color, footprint.localToWorldMatrix);
            if (round) UnityEditor.Handles.DrawWireDisc(Vector3.zero, Vector3.up, .5f);
            else UnityEditor.Handles.DrawWireCube(Vector3.zero, new Vector3(1f, 0f, 1f));
        }
#endif

        private void EnterFade()
        {
            if (_fade == null) BuildFadeMaterials();
            for (var i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].sharedMaterials = _fade[i];
                // draw with the Exit title so its sorting order applies to the faded house.
                _renderers[i].gameObject.layer = _fadeLayer;
            }
            _fading = true;
        }

        private void ExitFade()
        {
            _alpha = Mathf.Max(_alpha, 1f);
            if (!_fading || _renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].sharedMaterials = _opaque[i];
                _renderers[i].gameObject.layer = _opaqueLayers[i];
            }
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
