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

        public void Refresh(Color characterTint, float progress, bool blocked, float remaining, bool imminent, Camera camera)
        {
            var groundColor = progressRing.sharedMaterial.GetColor(ColorId);
            var blockedColor = new Color(0.8f, 0.76f, 0.85f, 1f);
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
                        : Vector3.Distance(camera.transform.position, pivot.position) * 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
                    pivot.localScale = Vector3.one * (height / camera.pixelHeight * 20f / countdown.fontSize);
                }
            }

            var color = blocked ? blockedColor : Color.Lerp(groundColor, characterTint, 0.3f);
            color.a = blocked ? blockedColor.a : groundColor.a;
            _properties ??= new MaterialPropertyBlock();
            _properties.Clear();
            _properties.SetFloat(ProgressId, 1);
            _properties.SetColor(ColorId, new Color(color.r, color.g, color.b, color.a * 0.22f));
            track.SetPropertyBlock(_properties);
            _properties.SetFloat(ProgressId, blocked ? 0 : Mathf.Clamp01(progress));
            _properties.SetColor(ColorId, color);
            progressRing.SetPropertyBlock(_properties);
        }
    }
}
