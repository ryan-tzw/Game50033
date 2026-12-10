namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Leans a cutscene sprite (e.g. a held cymbal) on screen. The 2D sprite shader always faces the camera and
    /// ignores the transform's rotation, so the lean goes through its <c>_SpriteRotation</c> property instead.
    /// Mirrors when the actor faces the other way (its hands are flipped with a negative scale).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CutsceneSpriteTilt : MonoBehaviour
    {
        private static readonly int SpriteRotationId = Shader.PropertyToID("_SpriteRotation");

        [Tooltip("Degrees on screen, counter-clockwise; mirrored when the actor faces left.")]
        [SerializeField] private float degrees;

        private SpriteRenderer _renderer;
        private MaterialPropertyBlock _block;
        private float _applied = float.NaN;

        private void OnEnable()
        {
            _applied = float.NaN;
            Apply();
        }

        // shows an Inspector change straight away in edit mode too.
        private void OnValidate()
        {
            _applied = float.NaN;
            if (isActiveAndEnabled) Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            var value = degrees * Mathf.Sign(transform.lossyScale.x);
            if (value == _applied) return;
            _block ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(SpriteRotationId, value);
            _renderer.SetPropertyBlock(_block);
            _applied = value;
        }
    }
}
