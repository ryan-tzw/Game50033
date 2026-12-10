namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    // These weapons use the built-in sprite material, which has no fire caster pass.
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class FirePlanarWeaponCaster : MonoBehaviour
    {
        internal static readonly List<FirePlanarWeaponCaster> Active = new(8);
        private static readonly int SpriteTextureId = Shader.PropertyToID("_BaseMap");

        [SerializeField] private Material casterTemplate;
        private SpriteRenderer _sprite;
        private Material _caster;
        private Texture _texture;
        private int _pass;

        private void OnEnable()
        {
            _sprite = GetComponent<SpriteRenderer>();
            Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        private void OnDestroy() => CoreUtils.Destroy(_caster);

        internal bool Prepare(int cameraLayers)
        {
            if (!casterTemplate || !_sprite.enabled || _sprite.forceRenderingOff || !_sprite.sprite ||
                _sprite.color.a <= .01f || (cameraLayers & (1 << gameObject.layer)) == 0)
                return false;

            if (!_caster)
            {
                _caster = CoreUtils.CreateEngineMaterial(casterTemplate.shader);
                _caster.CopyPropertiesFromMaterial(casterTemplate);
                _pass = _caster.FindPass("Fire Planar Caster");
            }

            var texture = _sprite.sprite.texture;
            if (_texture != texture)
            {
                _texture = texture;
                _caster.SetTexture(SpriteTextureId, texture);
            }
            return _pass >= 0;
        }

        internal void Draw(RasterCommandBuffer cmd) => cmd.DrawRenderer(_sprite, _caster, 0, _pass);
    }
}
