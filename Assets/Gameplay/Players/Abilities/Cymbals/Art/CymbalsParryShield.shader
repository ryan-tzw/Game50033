Shader "Game50033/Cymbals Parry Shield"
{
    // presentation only: the hex energy shield drawn on the parry arc.
    // CymbalsParryShield builds one small hexagon per cell and drives the appear, ripple and shatter values;
    // this shader cannot block or hit anything.
    Properties
    {
        _HotColor("Hot", Color) = (0.9, 0.96, 0.93, 1)
        _LightColor("Light", Color) = (0.7, 0.9, 0.8, 1)
        _BodyColor("Body", Color) = (0.44, 0.79, 0.61, 1)
        _FillAlpha("Cell Fill Opacity", Range(0, 1)) = 0.18
        _RimAlpha("Cell Rim Opacity", Range(0, 1)) = 0.75
        _RimWidth("Cell Rim Width", Range(0.01, 1)) = 0.25
        _Opacity("Overall Opacity", Range(0, 1)) = 1
        _Appear("Appear (m from centre)", Float) = 100
        _AppearSoftness("Appear Softness (m)", Float) = 0.2
        _Shatter("Shatter Progress", Range(0, 1)) = 0
        _ShatterDistance("Shatter Distance (m)", Float) = 0.35
        _ShatterFall("Shatter Fall (m)", Float) = 0.3
        _ShimmerRate("Shimmer Rate", Float) = 1.5
        _ShimmerAmount("Shimmer Amount", Range(0, 1)) = 0.35
        _RippleSpeed("Ripple Speed (m/s)", Float) = 3
        _RippleWidth("Ripple Width (m)", Float) = 0.12
        _RippleLife("Ripple Life (s)", Float) = 0.4
        _RippleBulge("Ripple Bulge (m)", Float) = 0.05
        _Height("Shield Height (m)", Float) = 0.6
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

            #define MAX_RIPPLES 8

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor, _LightColor, _BodyColor;
                float _FillAlpha, _RimAlpha, _RimWidth, _Opacity, _Appear, _AppearSoftness;
                float _Shatter, _ShatterDistance, _ShatterFall, _ShimmerRate, _ShimmerAmount;
                float _RippleSpeed, _RippleWidth, _RippleLife, _RippleBulge, _Height;
            CBUFFER_END

            // x = position along the arc (m, 0 at the centre), y = height (m), z = age (s), w = strength.
            float4 _Ripples[MAX_RIPPLES];

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;       // r: 0 at the cell centre, 1 on its rim
                float4 uv0 : TEXCOORD0;     // xy: the cell centre on the arc (m), z: random 0..1
                float4 uv1 : TEXCOORD1;     // xyz: the cell centre in object space
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float rim : TEXCOORD0;
                float4 cell : TEXCOORD1;    // xy: cell on the arc, z: random, w: shatter for this cell
                float ripple : TEXCOORD2;
            };

            float RippleAt(float2 cell)
            {
                float total = 0;
                [unroll] for (int i = 0; i < MAX_RIPPLES; i++)
                {
                    float4 r = _Ripples[i];
                    if (r.w <= 0 || r.z >= _RippleLife) continue;
                    float front = r.z * _RippleSpeed;
                    float d = distance(cell, r.xy);
                    float band = (d - front) / max(_RippleWidth, 0.001);
                    float fade = 1 - r.z / max(_RippleLife, 0.001);
                    // the contact point itself flashes, then a ring runs outwards through the cells.
                    float centre = saturate(1 - d / max(_RippleWidth * 1.5, 0.001)) * saturate(1 - r.z * 8);
                    total += (exp(-band * band) * fade + centre) * r.w;
                }
                return saturate(total);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 cell = input.uv0.xy;
                float seed = input.uv0.z;
                float3 centre = input.uv1.xyz;

                // pop in from the middle of the arc outwards: each cell grows from its own centre.
                float grow = saturate((_Appear - abs(cell.x) + seed * _AppearSoftness * 0.5) / max(_AppearSoftness, 0.001));
                grow = grow * grow * (3 - 2 * grow);

                // shatter: cells break away at staggered times, flying out from the shield and dropping.
                float delay = seed * 0.45;
                float s = saturate((_Shatter - delay) / 0.55);

                float ripple = RippleAt(cell);
                float scale = grow * (1 - s * s);
                float3 p = centre + (input.positionOS - centre) * scale;
                p += input.normalOS * (ripple * _RippleBulge + s * _ShatterDistance * (0.6 + seed * 0.8));
                p.y -= s * s * _ShatterFall;

                output.positionCS = TransformObjectToHClip(p);
                output.rim = input.color.r;
                output.cell = float4(cell, seed, s);
                output.ripple = ripple;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float seed = input.cell.z;
                float s = input.cell.w;
                float heightFade = saturate(input.cell.y / max(_Height, 0.001));
                // brighter toward the base where the shield meets the ground, a little softer on top.
                float lift = lerp(1.15, 0.8, heightFade);
                float shimmer = 1 - _ShimmerAmount * (0.5 + 0.5 * sin(_Time.y * _ShimmerRate * 6.2832 + seed * 6.2832));

                float rim = smoothstep(1 - _RimWidth, 1, input.rim);
                half3 color = lerp(_BodyColor.rgb, _LightColor.rgb, rim);
                float alpha = lerp(_FillAlpha, _RimAlpha, rim) * shimmer * lift;

                // ripples and breaking cells burn hot.
                float hot = saturate(input.ripple * 1.4 + s * 0.5);
                color = lerp(color, _HotColor.rgb, hot);
                alpha = saturate(alpha + input.ripple * 0.9 + s * 0.3) * (1 - s);
                return half4(color, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
