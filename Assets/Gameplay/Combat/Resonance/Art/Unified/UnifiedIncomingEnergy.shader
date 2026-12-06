Shader "Game50033/Resonance/Incoming Energy"
{
    Properties
    {
        [PerRendererData] _MainTex("Downloaded sheet", 2D) = "white" {}
        _FrameRect("Frame UV rectangle", Vector) = (0,0,1,1)
        _TintColor("Instrument hue", Color) = (1,1,1,1)
        _CoreColor("Bright core", Color) = (1,0.94,0.8,1)
        _Intensity("Intensity", Float) = 1
        _Taper("Taper tail", Range(0,1)) = 0
        _LocalUV("Map local UV into frame", Float) = 0
        _AlphaPower("Downloaded light alpha response", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _FrameRect;
            half4 _TintColor, _CoreColor;
            float _Intensity, _Taper, _LocalUV, _AlphaPower;
            CBUFFER_END
            struct A { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V Vert(A input) { V o; o.positionCS=TransformObjectToHClip(input.positionOS);o.uv=input.uv;o.color=input.color;return o; }
            half4 Frag(V input):SV_Target
            {
                float2 local = _LocalUV > 0.5 ? input.uv : (input.uv-_FrameRect.xy)/max(_FrameRect.zw,0.00001);
                float2 uv = _LocalUV > 0.5 ? _FrameRect.xy + input.uv*_FrameRect.zw : input.uv;
                half4 source = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                half light = max(source.r,max(source.g,source.b));
                half white = smoothstep(0.65,0.97,min(source.r,min(source.g,source.b)));
                half3 color = lerp(_TintColor.rgb*(0.35+light*0.65),_CoreColor.rgb,white);
                float tail = lerp(1,pow(saturate(local.y),0.65)*smoothstep(0,0.12,local.y),_Taper);
                float tip = lerp(1,1-smoothstep(0.94,1,local.y),_Taper);
                float halfWidth = lerp(0.06,0.5,saturate(local.y));
                float silhouette = lerp(1,1-smoothstep(halfWidth*0.65,halfWidth,abs(local.x-0.5)),_Taper);
                // Preserve zero-alpha coverage; lift the very low-alpha exported light for this non-HDR preview.
                return half4(color*input.color.rgb*_Intensity,pow(source.a,max(0.1,_AlphaPower))*input.color.a*_TintColor.a*tail*tip*silhouette);
            }
            ENDHLSL
        }
    }
}
