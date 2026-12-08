Shader "Crescendo/Boss Discordance Ink"
{
    Properties
    {
        [PerRendererData] [NoScaleOffset] _MainTex ("Sprite atlas", 2D) = "white" {}
        [HideInInspector] _InkTint ("Impression tint", Color) = (1,1,1,1)
        [HideInInspector] _InkImpression ("Flip XY, rotation, impression enabled", Vector) = (1,1,0,0)
        [HideInInspector] _InkOffset ("Impression offset", Vector) = (0,0,0,0)
        [HideInInspector] _InkScale ("Impression centre and scale", Vector) = (0,0,1,0)
        [HideInInspector] _SpritePivot ("Sprite pivot", Vector) = (0,0,0,0)
    }
    SubShader
    {
        // Draw in the character pass after the boss sprite has contributed its depth.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="AlphaTest+49" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            Cull Off
            ZTest LEqual
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _InkTint;
                float4 _InkImpression, _InkOffset, _InkScale, _SpritePivot;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    output.color.rgb = SRGBToLinear(output.color.rgb);
                #endif
                if (_InkImpression.w > .5)
                {
                    // Match the avatar's billboard projection and use its physical sprite plane for depth.
                    float2 local = input.positionOS.xy * _InkImpression.xy;
                    local = _InkScale.xy + (local - _InkScale.xy) * _InkScale.z;
                    float2 scale = float2(length(TransformObjectToWorldDir(float3(1,0,0), false)),
                                          length(TransformObjectToWorldDir(float3(0,1,0), false)));
                    float2 offset = (local - _SpritePivot.xy) * scale;
                    float s, c;
                    sincos(radians(_InkImpression.z), s, c);
                    offset = float2(c * offset.x - s * offset.y, s * offset.x + c * offset.y);
                    float3 pivot = TransformWorldToView(TransformObjectToWorld(float3(_SpritePivot.xy, 0)));
                    output.positionCS = TransformWViewToHClip(pivot + float3(offset + _InkOffset.xy, 0));
                    float3 depth = TransformWorldToView(TransformObjectToWorld(float3(local, 0)));
                    float4 depthCS = TransformWViewToHClip(depth + float3(_InkOffset.xy, -_InkOffset.z));
                    output.positionCS.z = depthCS.z / depthCS.w * output.positionCS.w;
                    output.color = _InkTint;
                }
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                if (_InkImpression.w > .5)
                    color.a *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).a;
                else if (input.uv.z > 1.5)
                    color.a *= (1 - smoothstep(.64, 1, abs(input.uv.x)))
                        * (1 - smoothstep(.87, 1, abs(input.uv.y)));
                else if (input.uv.z > .5)
                {
                    float field = 1 - smoothstep(.28, 1.22, length(input.uv.xy) * 1.22);
                    color.a *= field;
                    half3 plum = half3(.26, .08, .43);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        plum = SRGBToLinear(plum);
                    #endif
                    color.rgb = lerp(plum, color.rgb, field);
                }
                return half4(color.rgb * color.a, color.a);
            }
            ENDHLSL
        }
    }
}
