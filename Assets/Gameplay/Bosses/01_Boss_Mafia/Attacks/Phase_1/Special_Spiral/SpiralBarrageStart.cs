using UnityEngine;

namespace Game50033
{
    public class SpiralBarrageStart : MonoBehaviour
    {
        private static readonly int StartTimeId = Shader.PropertyToID("_StartTime");

        private void OnEnable()
        {
            var meshRenderer = GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(block);
            block.SetFloat(StartTimeId, Time.timeSinceLevelLoad); // matches _Time.y in the shader
            meshRenderer.SetPropertyBlock(block);
        }
    }
}
