namespace Game50033
{
    using UnityEngine;

    public sealed class RevivalEffect : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer lightSprite;
        private MaterialPropertyBlock _properties;
        private static readonly int ApproachId = Animator.StringToHash("Base Layer.Approach");
        private static readonly int FinishId = Animator.StringToHash("Base Layer.Finish");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        public bool FinishComplete => animator.GetCurrentAnimatorStateInfo(0).fullPathHash == FinishId
            && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f;
        public bool IsConfigured => animator != null && animator.runtimeAnimatorController != null && lightSprite != null;
        public void SetApproach(float progress, float initialIntensity, float peakIntensity)
        {
            animator.speed = 0;
            animator.Play(ApproachId, 0, Mathf.Clamp01(progress));
            animator.Update(0);
            SetIntensity(Mathf.SmoothStep(initialIntensity, peakIntensity, progress));
        }

        public void PlayFinish(float intensity)
        {
            animator.speed = 1;
            animator.Play(FinishId, 0, 0);
            animator.Update(0);
            SetIntensity(intensity);
        }

        public void SetBillboard(Camera camera, float width, float height)
        {
            if (camera != null) transform.rotation = camera.transform.rotation;
            transform.localScale = new Vector3(width * 576f / 522f, height, 1f);
        }

        private void SetIntensity(float intensity)
        {
            _properties ??= new MaterialPropertyBlock();
            lightSprite.GetPropertyBlock(_properties);
            _properties.SetFloat(IntensityId, Mathf.Max(0, intensity));
            lightSprite.SetPropertyBlock(_properties);
        }

        public void Clear()
        {
            if (!IsConfigured) return;
            animator.speed = 0;
            lightSprite.sprite = null;
        }
    }
}
