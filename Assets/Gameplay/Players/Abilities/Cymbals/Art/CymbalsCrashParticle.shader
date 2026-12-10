Shader "Game50033/Cymbals Crash Particle"
{
    // presentation only: procedural Crash particles. Each particle animates from its own age, so the
    // emitter only places them. Needs the vertex streams Position, Color, UV, AgePercent, StableRandom.x;
    // the Spike shape is a mesh particle and also needs Normal (UV.y runs from its base to its point).
    Properties
    {
        [Enum(Burst,0,Spike,1,Dust,2,Streak,3,Aftermath,4)] _Shape("Shape", Float) = 0
        _HotColor("Hot", Color) = (0.9, 0.96, 0.93, 1)
        _BodyColor("Body", Color) = (0.44, 0.79, 0.61, 1)
        _RimColor("Rim", Color) = (0.7, 0.9, 0.8, 1)
        _DeepColor("Deep", Color) = (0.24, 0.43, 0.34, 1)
        _Shards("Burst Shards", Float) = 11
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor, _BodyColor, _RimColor, _DeepColor;
                float _Shape, _Shards;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uvAgeSeed = input.uvAgeSeed;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half Step4(half a) { return floor(saturate(a) * 4 + 0.5) / 4; }

            // core flash, a broken crown and shards flying off the clash point.
            half4 Burst(float2 c, float age, float seed)
            {
                float r = length(c);
                float theta = atan2(c.y, c.x) / (2 * PI) + 0.5;
                half3 color = 0;
                half alpha = 0;

                // compression flash: big for the first frames, then collapses.
                float core = lerp(0.55, 0.0, saturate(age * 2.2));
                if (r < core) { color = _HotColor.rgb; alpha = 1; }

                // crown: a ring that snaps outward, with gaps so it reads as broken.
                float ringRadius = lerp(0.2, 0.92, 1 - pow(1 - saturate(age * 1.6), 3));
                float ringWidth = lerp(0.14, 0.03, saturate(age * 1.4));
                float gap = frac(theta * 7 + seed * 3.1);
                if (abs(r - ringRadius) < ringWidth && gap > 0.22 && age < 0.75 && alpha < 1)
                {
                    color = _RimColor.rgb;
                    alpha = 0.85;
                }

                // shards: one spike per sector, at a jittered angle and length, detaching outward.
                float count = max(3, _Shards);
                float sector = floor(theta * count);
                float h = Hash(sector + seed * 17.0);
                float centre = (sector + 0.25 + 0.5 * h) / count;
                float d = abs(theta - centre) * 2 * PI * r;
                float spike = lerp(0.55, 1.0, Hash(sector * 3.7 + seed));
                float travel = 1 - pow(1 - saturate(age * 1.8), 2);
                float inner = travel * spike * 0.65;
                float outer = min(1, (0.35 + travel * 0.75)) * spike;
                float span = max(outer - inner, 0.001);
                float along = (r - inner) / span;
                float width = 0.07 * (1 - along) * (1 - age);
                if (r > inner && r < outer && d < width && alpha < 1)
                {
                    color = along < 0.35 ? _HotColor.rgb : _BodyColor.rgb;
                    alpha = 1;
                }

                alpha *= 1 - smoothstep(0.7, 1.0, age);
                return half4(color, alpha);
            }

            // a faceted spike of ground; the emitter grows and sinks it, this only shades its facets.
            half4 Spike(float along, float3 normal, float age)
            {
                // a key light from the upper left of the screen, so the facets read the same from any aim.
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 toViewer = UNITY_MATRIX_V[2].xyz;
                float3 light = normalize(-0.55 * right + float3(0, 0.75, 0) + 0.35 * toViewer);
                float lit = dot(normalize(normal), light);
                half3 color = lit > 0.65 ? _RimColor.rgb : lit > 0.1 ? _BodyColor.rgb : _DeepColor.rgb;
                // the point flashes hot only as the spike bursts up, and the foot stays dark against the floor.
                if (along > 0.8 && age < 0.22) color = _HotColor.rgb;
                else if (along < 0.12) color = _DeepColor.rgb;
                return half4(color, 1);
            }

            // a puff that swells and thins out, with a ragged edge.
            half4 Dust(float2 c, float age, float seed)
            {
                float r = length(c);
                float radius = lerp(0.45, 1.0, 1 - pow(1 - age, 2));
                float theta = atan2(c.y, c.x);
                float ragged = 0.85 + 0.15 * Hash(floor(theta * 2.5 + seed * 7.0));
                if (r > radius * ragged) return 0;
                half alpha = Step4(pow(1 - age, 1.4) * (r < radius * 0.55 ? 1.0 : 0.6));
                return half4(1, 1, 1, alpha);
            }

            // a diamond streak for the sidewash; the renderer stretches it along the velocity.
            half4 Streak(float2 c, float age)
            {
                float shape = abs(c.x) + abs(c.y);
                float size = 1 - age * 0.6;
                if (shape > size) return 0;
                half3 color = shape < size * 0.45 ? _HotColor.rgb : _RimColor.rgb;
                return half4(color, Step4(1 - age));
            }

            half4 Aftermath(float2 c, float age, float seed)
            {
                float expansion = 1 - (1 - age) * (1 - age);
                float radius = lerp(0.52, 0.96, expansion);
                c.x += c.y * (seed - 0.5) * 0.7;
                float2 cloud = c / float2(radius, radius * lerp(0.55, 0.48, age));
                float grain = Hash(dot(floor(c * 12), float2(1, 73)) + seed * 49);
                float shape = length(cloud) + 0.23 * (grain - 0.5)
                    + 0.13 * sin(cloud.x * 6 + cloud.y * 4 + seed * 20);
                float edge = 1 - smoothstep(0.42, 0.95, shape);
                float fade = smoothstep(0, 0.035, age) * (1 - smoothstep(0.18, 1, age));
                return half4(lerp(0.76, 1, grain).xxx, edge * fade * lerp(0.50, 1, grain));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 c = input.uvAgeSeed.xy * 2 - 1;
                float age = saturate(input.uvAgeSeed.z);
                float seed = input.uvAgeSeed.w;
                half4 result;
                if (_Shape < 0.5) result = Burst(c, age, seed);
                else if (_Shape < 1.5) result = Spike(input.uvAgeSeed.y, input.normalWS, age);
                else if (_Shape < 2.5) result = Dust(c, age, seed);
                else if (_Shape < 3.5) result = Streak(c, age);
                else result = Aftermath(c, age, seed);
                result.rgb *= input.color.rgb;
                result.a *= input.color.a;
                clip(result.a - 0.01);
                return result;
            }
            ENDHLSL
        }
    }
}
