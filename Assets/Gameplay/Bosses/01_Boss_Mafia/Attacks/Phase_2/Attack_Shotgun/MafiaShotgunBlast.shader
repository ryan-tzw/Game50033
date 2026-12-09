Shader "Crescendo/Mafia Shotgun Blast"
{
    Properties { [NoScaleOffset] _PelletMap("Pellet Sprite", 2D) = "white" {} }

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

            TEXTURE2D(_PelletMap);
            SAMPLER(sampler_PelletMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _PelletUv;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 shape : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 shape : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.shape = input.shape;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = uv * 2 - 1;
                float style = input.shape.x;
                float alpha;
                float3 color;
                if (style < .5)
                {
                    float radius = length(p);
                    float angle = abs(atan2(p.x, p.y));
                    float facing = 1 - smoothstep(input.shape.y * .8, input.shape.y, angle);
                    float body = (1 - smoothstep(.03, 1, radius)) * .78;
                    float front = smoothstep(.67, .88, radius) * (1 - smoothstep(.88, 1, radius)) * .54;
                    alpha = (body + front) * facing;
                    color = lerp(float3(1.75, .40, .065), float3(2.25, 1.34, .58), saturate(body * 1.2 + front));
                }
                else if (style < 1.5)
                {
                    float tail = smoothstep(0, .54, uv.x) * (1 - smoothstep(.55, 1, uv.x));
                    tail *= 1 - smoothstep(.32, .98, abs(p.y));
                    float2 headUv = float2((uv.x - .65) / .35, uv.y);
                    float headMask = step(0, headUv.x);
                    float4 pellet = SAMPLE_TEXTURE2D(_PelletMap, sampler_PelletMap, lerp(_PelletUv.xy, _PelletUv.zw, saturate(headUv)));
                    float head = pellet.a * headMask;
                    alpha = max(tail * .72, head);
                    color = lerp(float3(1.85, .52, .085), pellet.rgb * .38 + float3(1.48, 1.05, .59), head);
                }
                else if (style < 2.5)
                {
                    float noise = frac(sin(dot(floor(p * 7), float2(17.17, 41.73)) + input.shape.y) * 9137.33);
                    alpha = (1 - smoothstep(.14, .98, length(p) + (noise - .5) * .16));
                    color = lerp(float3(.21, .19, .17), float3(.49, .41, .35), alpha);
                }
                else
                {
                    float radial = length(p);
                    float edge = abs(p.y) + max(0, p.x - .15) * .42;
                    float jets = .20 + .24 * pow(abs(cos(p.x * 10.0)), 2);
                    float core = (1 - smoothstep(.09, .26, abs(p.y))) * (1 - smoothstep(.36, .78, abs(p.x)));
                    float spikes = (1 - smoothstep(jets * .62, jets, edge)) * (1 - smoothstep(.65, 1, abs(p.x)));
                    float halo = (1 - smoothstep(0, 1, radial)) * .56;
                    alpha = max(core, max(spikes, halo));
                    color = lerp(float3(1.90, .48, .07), float3(2.5, 1.89, .99), core);
                }

                alpha *= input.color.a;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
