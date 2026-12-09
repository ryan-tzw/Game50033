Shader "Game50033/Procedural Hit Impact"
{
    Properties
    {
        [HideInInspector] _ImpactParameters ("Variant, direction, seed, fragments", Vector) = (10, 0.8, 0, 4)
        [HideInInspector] _ImpactAge ("Normalised age and milliseconds", Vector) = (0, 0, 0, 0)
        [HideInInspector] _EnergyColor ("Energy", Vector) = (0.9, 0.8, 0.65, 1)
        [HideInInspector] _CoreColor ("Core", Vector) = (1, 0.96, 0.87, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "Hit Impact"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ImpactParameters;
                float4 _ImpactAge;
                float4 _EnergyColor;
                float4 _CoreColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float ImpactHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ImpactNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(ImpactHash(cell), ImpactHash(cell + float2(1, 0)), f.x),
                            lerp(ImpactHash(cell + float2(0, 1)), ImpactHash(cell + 1.0), f.x), f.y);
            }

            float ImpactFbm(float2 p)
            {
                return 0.57 * ImpactNoise(p) + 0.28 * ImpactNoise(p * 2.1 + 17.0)
                     + 0.15 * ImpactNoise(p * 4.3 - 8.0);
            }

            float Band(float distance, float width)
            {
                return 1.0 - smoothstep(width * 0.3, width, abs(distance));
            }

            float Disc(float distance, float radius)
            {
                return 1.0 - smoothstep(radius * 0.83, radius, distance);
            }

            float SegmentDistance(float2 p, float2 start, float2 end)
            {
                float2 segment = end - start;
                return length(p - start - segment * saturate(dot(p - start, segment) / max(dot(segment, segment), 0.00001)));
            }

            float2 Rotate(float2 p, float angle)
            {
                float sine, cosine;
                sincos(angle, sine, cosine);
                return float2(cosine * p.x + sine * p.y, -sine * p.x + cosine * p.y);
            }

            float Blade(float2 p, float extent, float width)
            {
                float taper = max(0.0, 1.0 - abs(p.x) / extent);
                return 1.0 - smoothstep(0.0, 0.009, max(abs(p.y) - width * taper, abs(p.x) - extent));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float variant = _ImpactParameters.x;
                float bias = _ImpactParameters.y;
                float seed = _ImpactParameters.z;
                int fragmentCount = (int)_ImpactParameters.w;
                float age = saturate(_ImpactAge.x);
                float remaining = 1.0 - age;
                float life = pow(remaining, 1.35);
                float ease = 1.0 - pow(remaining, 2.7);
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);
                float flash = exp(-age * 14.0) * Disc(radius, 0.07 + 0.10 * ease);
                float ring1, ring2, slash;
                bool resonance = variant < 6.0;
                float heavy = step(10.5, variant);

                if (resonance)
                {
                    // variant 4: harmonic interference.
                    float echoAge = saturate((age - 0.20) / 0.80);
                    float echoEase = 1.0 - pow(1.0 - echoAge, 2.7);
                    float echoLife = step(0.20, age) * pow(1.0 - echoAge, 1.6);
                    float2 a = p - float2(0.10 * bias * ease, 0.0);
                    a.x /= 1.0 + 0.30 * bias;
                    float r = length(a);
                    float angle = atan2(a.y, a.x);
                    float warp = 0.026 * sin(angle * 5.0 + age * 7.0) + 0.012 * sin(angle * 9.0 - age * 9.0);
                    float waveRadius = 0.07 + 0.40 * ease;
                    float wave1 = Band(r + warp - waveRadius, 0.027 * (1.0 - 0.55 * age));
                    float wave2 = Band(r - warp - waveRadius * 0.82, 0.021 * (1.0 - 0.50 * age));
                    ring1 = (wave1 + wave2 * 0.85 + wave1 * wave2 * 0.7) * life * 1.35;
                    float echoRadius = length(a - float2(0.075 * bias * echoEase, 0.0));
                    ring2 = Band(echoRadius - (0.05 + 0.32 * echoEase) + 0.019 * sin(angle * 6.0 - echoAge * 9.0), 0.022)
                          * echoLife * 1.35;
                    float wave = Band(a.y - 0.075 * sin(a.x * 18.0 - age * 8.0) * exp(-abs(a.x) * 3.0), 0.012)
                               * Disc(abs(a.x), 0.10 + 0.42 * ease);
                    slash = wave * pow(remaining, 3.5) * 1.6;
                }
                else
                {
                    // variants 10 and 11: angular tick and pressure fracture.
                    float2 a = p - float2(0.075 * bias * ease, 0.0);
                    a.x /= 1.0 + 0.20 * bias;
                    float angle = atan2(a.y, a.x);
                    float decay = pow(remaining, 1.8);
                    float attack = pow(remaining, 3.1);
                    float noise = ImpactFbm(a * 22.0 + float2(seed, age * 5.0));
                    float2 d = Rotate(a, 0.18);
                    float diamond = pow(pow(abs(d.x), 1.27) + pow(abs(d.y), 1.27), 0.7874);
                    float waveRadius = 0.035 + lerp(0.25, 0.47, heavy) * ease;
                    float cracks = smoothstep(0.25, 0.52, ImpactNoise(float2(angle * 5.0 + seed, age * 1.6)));
                    ring1 = Band(diamond - waveRadius + (noise - 0.5) * 0.018, 0.025 + 0.013 * heavy)
                          * decay * lerp(0.8, 1.8, heavy) * lerp(1.0, cracks, heavy * 0.85);
                    slash = attack * (Blade(Rotate(a, 0.1), 0.12 + lerp(0.16, 0.31, heavy) * ease, 0.032 + 0.012 * heavy)
                                    + Blade(Rotate(a, 1.57), 0.11 + lerp(0.06, 0.22, heavy) * ease, 0.027) * 0.8) * 1.65;
                    ring2 = heavy * Band(diamond - (0.04 + 0.21 * ease), 0.025) * attack * 0.6;
                    flash = flash * lerp(0.95, 1.65, heavy) + heavy * exp(-age * 22.0) * Disc(radius, 0.15) * 0.6;
                }

                float fragments = 0.0;
                [loop] for (int i = 0; i < min(fragmentCount, 10); i++)
                {
                    float variation = ImpactHash(float2(i, seed + 7.0));
                    float angle = i * 2.399963 + ImpactHash(float2(i, seed)) * 1.2;
                    float2 direction = normalize(float2(cos(angle) + 0.63 * bias, sin(angle)));
                    float distance = (0.065 + ease * (0.32 + 0.26 * variation)) * lerp(0.63, 1.0, resonance ? 1.0 : heavy);
                    float2 end = direction * distance + float2(0.09 * bias * ease, 0.0);
                    float2 start = end - direction * (0.045 + 0.075 * variation) * (1.0 - age * 0.72);
                    fragments += Band(SegmentDistance(p, start, end), 0.012 * (1.0 - age * 0.7))
                               * life * (0.45 + 0.55 * variation);
                }

                float3 energy = _EnergyColor.rgb;
                float3 gold = _CoreColor.rgb;
                float energyAmount = ring1 * 0.95 + ring2 * 0.68 + slash * 0.55;
                if (!resonance)
                {
                    float3 color = lerp(energy, gold, lerp(0.60, 0.37, heavy)) * energyAmount
                                 + gold * (ring1 * 0.38 + ring2 * 0.52 + slash * 1.05 + flash * 1.35 + fragments * 0.90);
                    return half4(color, 0.0);
                }

                float3 color = energy * energyAmount + lerp(energy, gold, 0.60) * (ring1 * 0.26 + ring2 * 0.58 + slash * 0.85)
                             + gold * (flash * 1.35 + fragments * 0.90 + slash * 0.36);
                // clear core overlays the additive waves and scene in the same order as the reference.
                float milliseconds = _ImpactAge.y;
                float envelope = 1.0 - smoothstep(18.0, 100.0, milliseconds);
                float coreRadius = 0.115 * (1.0 - 0.28 * smoothstep(25.0, 100.0, milliseconds));
                float outer = saturate(Disc(radius, coreRadius * 1.55) * envelope * 0.38);
                float inner = saturate(Disc(radius, coreRadius) * envelope * 1.28);
                color = lerp(lerp(color, gold, outer), lerp(gold, float3(1, 1, 1), 0.28), inner);
                return half4(color, 1.0 - (1.0 - outer) * (1.0 - inner));
            }
            ENDHLSL
        }
    }
}
