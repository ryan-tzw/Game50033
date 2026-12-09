Shader "Game50033/Revival Progress"
{
    Properties
    {
        _Color("Ring colour", Color) = (1,0.86,0.55,0.65)
        _Progress("Clockwise progress", Range(0,1)) = 1
        _Inset("Edge inset", Range(0,0.4)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Progress, _Inset;
            CBUFFER_END
            struct A { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS); o.uv=v.uv; return o; }
            half4 Frag(V i) : SV_Target
            {
                clip(_Progress - 0.0001);
                clip(_Progress - i.uv.x);
                float edgeDistance = min(i.uv.y, 1 - i.uv.y);
                half edge = smoothstep(_Inset, _Inset + 0.1, edgeDistance);
                return half4(_Color.rgb, _Color.a*edge);
            }
            ENDHLSL
        }
    }
}
