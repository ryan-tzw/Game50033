namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UI;

    public sealed class DownedIndicator : MonoBehaviour
    {
        [SerializeField] private Renderer track;
        [SerializeField] private Renderer progressRing;
        [SerializeField] private Text countdown;
        private MaterialPropertyBlock _properties;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int InsetId = Shader.PropertyToID("_Inset");

        public void Refresh(Color characterTint, float progress, bool blocked, float remaining, bool imminent,
            Camera camera, PlayerRevivalTuning tuning)
        {
            var groundColor = progressRing.sharedMaterial.GetColor(ColorId);
            countdown.gameObject.SetActive(!blocked);
            if (!blocked)
            {
                var seconds = Mathf.CeilToInt(remaining);
                countdown.text = seconds.ToString();
                countdown.color = imminent ? Color.white : new Color(groundColor.r, groundColor.g, groundColor.b, 1);
                var pivot = countdown.transform.parent;
                if (camera != null && camera.pixelHeight > 0)
                {
                    pivot.rotation = camera.transform.rotation;
                    var height = camera.orthographic ? camera.orthographicSize * 2f
                        : camera.WorldToViewportPoint(pivot.position).z * 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
                    pivot.localScale = Vector3.one * (height * tuning.countdownHeightAt1080 / (1080f * countdown.fontSize));
                }
            }

            track.transform.localScale = progressRing.transform.localScale = new Vector3(tuning.ringScale, 1f, tuning.ringScale);
            var color = Color.Lerp(groundColor, characterTint, 0.2f);
            color.a = groundColor.a;
            _properties ??= new MaterialPropertyBlock();
            _properties.Clear();
            _properties.SetFloat(ProgressId, 1);
            _properties.SetColor(ColorId, blocked ? tuning.blockedRing : tuning.ringTrack);
            track.SetPropertyBlock(_properties);
            _properties.SetFloat(ProgressId, blocked ? 0 : Mathf.Clamp01(progress));
            _properties.SetFloat(InsetId, 0.19f);
            _properties.SetColor(ColorId, color);
            progressRing.SetPropertyBlock(_properties);
        }
    }
}
