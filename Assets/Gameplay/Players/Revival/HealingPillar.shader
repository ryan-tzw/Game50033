// References:
//
// UV-based progress ring rendering:
// https://www.litfamiliar.com/posts/progressring/
//
// URP unlit shader structure:
// https://docs.unity3d.com/6000.3/Documentation/Manual/urp/writing-shaders-urp-basic-unlit-structure.html
//
// Fragment clipping:
// https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-clip
//
// Smooth edge interpolation:
// https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-smoothstep
//
// ShaderLab blending:
// https://docs.unity3d.com/6000.3/Documentation/Manual/SL-Blend.html
Shader "Game50033/Healing Pillar Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex("Healing Light Pillar sprite", 2D) = "white" {}
        [HDR] _Tint("Ivory gold tint", Color) = (1.2,1.08,0.85,1)
        _Intensity("Light intensity", Range(0,2)) = 0.6
        _Saturation("Source saturation", Range(0,1)) = 0.32
        _EdgeFeather("Top and bottom edge feather", Range(0.001,0.2)) = 0.08
        _AlphaFloor("Faint haze cut-off", Range(0,0.2)) = 0.05
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Intensity, _Saturation, _EdgeFeather, _AlphaFloor;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 frameUV : TEXCOORD1; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                // Frames are 522 by 576 with 576 pixels per unit
                o.frameUV = float2(v.positionOS.x / (522.0/576.0) + 0.5, v.positionOS.y + 0.2);
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 edge = min(i.frameUV, 1-i.frameUV);
                // Fade the frame edges to hide the rectangular haze
                half feather = smoothstep(0, 0.3, edge.x) * smoothstep(0, _EdgeFeather, edge.y);
                source.a = saturate((source.a - _AlphaFloor) / (1 - _AlphaFloor));
                half luminance = dot(source.rgb, half3(0.2126,0.7152,0.0722));
                half coverage = source.a * i.color.a * _Tint.a * feather;
                half3 light = lerp(luminance.xxx, source.rgb, _Saturation) * _Tint.rgb;
                light *= coverage * i.color.rgb * _Intensity;
                // A tinted body survives bright backgrounds while the core still blooms.
                return half4(light, saturate(coverage * _Intensity * 0.7));
            }
            ENDHLSL
        }
    }
}

