Shader "Crescendo/Mafia Spiral Tracers"
{
    Properties { [NoScaleOffset] _SpiralAtlas("Bullet and impact atlas", 2D) = "white" {} }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Rendering/BossWarningShading.hlsl"

            TEXTURE2D(_SpiralAtlas);
            SAMPLER(sampler_SpiralAtlas);

            CBUFFER_START(UnityPerMaterial)
                float4 _TelegraphColor;
                float _SpiralSpriteMode;
                float4 _Tracer; // age, count, length, speed
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 lane : TEXCOORD0; float2 lengthSeed : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 lane : TEXCOORD0; float2 lengthSeed : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.lane = input.lane;
                output.lengthSeed = input.lengthSeed;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_SpiralSpriteMode > .5)
                {
                    half4 sprite = SAMPLE_TEXTURE2D(_SpiralAtlas, sampler_SpiralAtlas, input.lane);
                    clip(sprite.a - .01);
                    return half4(sprite.rgb * sprite.a, sprite.a);
                }

                float distance = input.lane.x * input.lengthSeed.x;
                float spacing = input.lengthSeed.x / _Tracer.y;
                float cycle = frac((distance - _Tracer.x * _Tracer.w) / spacing + input.lengthSeed.y);
                float portion = min(.48, _Tracer.z / spacing);
                float streak = smoothstep(0, portion * .36, cycle) *
                    (1 - smoothstep(portion * .82, portion, cycle));
                float across = abs(input.lane.y * 2 - 1);
                float4 ink = BossWarningInk(_TelegraphColor, across);
                return ink * BossWarningEdge(across) * lerp(.15, .98, streak) * lerp(1, .58, input.lane.x);
            }
            ENDHLSL
        }
    }
}
