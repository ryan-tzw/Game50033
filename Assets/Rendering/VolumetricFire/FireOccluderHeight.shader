Shader "Hidden/Crescendo/Fire Occluder Height"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One One
        BlendOp Max
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        float4 _CrescendoFireLightBounds;
        float _CrescendoFireOccluderFloor;
        float4 _FireActorShape; // centre XZ, top Y, height
        float4 _FireActorAxis; // width axis XZ, half width, half depth

        float4 OccluderClip(float2 worldXZ)
        {
            float2 clip = (worldXZ - _CrescendoFireLightBounds.xy) * _CrescendoFireLightBounds.zw * 2.0 - 1.0;
#if UNITY_UV_STARTS_AT_TOP
            clip.y = -clip.y;
#endif
            return float4(clip, UNITY_NEAR_CLIP_VALUE, 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "Environment Height"
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height : TEXCOORD0;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                float3 world = TransformObjectToWorld(positionOS);
                Varyings output;
                output.positionCS = OccluderClip(world.xz);
                output.height = world.y - _CrescendoFireOccluderFloor;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                return float4(max(0.0, input.height), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Actor Height"
            ColorMask G
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 xy : TEXCOORD0;
            };
            Varyings Vert(uint vertexID : SV_VertexID)
            {
                float2 xy = GetQuadTexCoord(vertexID) * 2.0 - 1.0;
                float2 widthAxis = _FireActorAxis.xy;
                float2 depthAxis = float2(-widthAxis.y, widthAxis.x);
                float2 worldXZ = _FireActorShape.xy + widthAxis * (xy.x * _FireActorAxis.z) +
                    depthAxis * (xy.y * _FireActorAxis.w);

                Varyings output;
                output.positionCS = OccluderClip(worldXZ);
                output.xy = xy;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                // A narrower crown above the shoulders gives a directional silhouette in plan view.
                float2 xy = abs(input.xy);
                float crown = 1.0 - smoothstep(.52, .72, xy.x);
                float shoulders = 1.0 - smoothstep(.85, 1.0, xy.x);
                float profile = max(crown, shoulders * .65) * (1.0 - smoothstep(.72, 1.0, xy.y));
                float height = _FireActorShape.z - _FireActorShape.w * (1.0 - profile);
                clip(profile - .01);
                return float4(0.0, max(0.0, height - _CrescendoFireOccluderFloor), 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
