Shader "Game50033/Cymbals Crash Bands"
{
    // Presentation only: rounded impact wave and conal damage preview.
    // CymbalsCrashWaves drives the band fronts and fades each frame; this shader cannot hit anything.
    Properties
    {
        _HotColor("Hot", Color) = (0.9, 0.96, 0.93, 1)
        _BodyColor("Body", Color) = (0.44, 0.79, 0.61, 1)
        _RimColor("Rim", Color) = (0.7, 0.9, 0.8, 1)
        _Fronts("Band Fronts (normalised radius)", Vector) = (0, 0, 0, 0)
        _BandAlpha("Band Opacity", Vector) = (0, 0, 0, 0)
        _Thickness("Band Thickness", Float) = 0.14
        _Wash("Wash Opacity", Float) = 0.12
        _WashAlpha("Wash Fade", Float) = 0
        _EdgeTaper("Lateral Taper", Range(0, 1)) = 0.28
        _Preview("Windup Preview", Float) = 0
        _Charge("Preview Charge", Float) = 0
        _PreviewFill("Preview Fill", Float) = 0.2
        _PreviewOutline("Preview Outline", Float) = 0.6
        _OutlineWidth("Preview Outline Width (m)", Float) = 0.04
        _Reach("Outer Radius (m)", Float) = 1
        _HalfSlope("Half Width Per Metre", Float) = 0.5
        _Breakup("Breakup", Range(0, 1)) = 0.55
        _Cell("Breakup Cell (m)", Float) = 0.07
        _Seed("Seed", Float) = 0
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
                half4 _HotColor, _BodyColor, _RimColor;
                float4 _Fronts, _BandAlpha;
                float _Thickness, _Wash, _WashAlpha, _Reach, _HalfSlope, _Breakup, _Cell, _Seed;
                float _Preview, _Charge, _PreviewFill, _PreviewOutline, _OutlineWidth, _EdgeTaper;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS;
                output.world = TransformObjectToWorld(input.positionOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // the mesh is in metres: tip at the origin, opening along +Z.
                float2 p = input.local.xz;
                float r = length(p) / max(_Reach, 0.001);
                float halfWidth = max(p.y * _HalfSlope, 0.0001);
                float toEdge = halfWidth - abs(p.x);
                float noise = Hash(floor(input.world.xz / max(_Cell, 0.005)) + _Seed);

                half3 color = _BodyColor.rgb;
                half alpha = 0;

                // windup: the full outline, with a fill that grows from the tip as the slam charges.
                if (_Preview > 0.5)
                {
                    float flankDistance = toEdge * rsqrt(1 + _HalfSlope * _HalfSlope);
                    bool outline = flankDistance < _OutlineWidth || (1 - r) * _Reach < _OutlineWidth;
                    bool charged = r < _Charge;
                    bool chargeFront = charged && r > _Charge - _OutlineWidth / max(_Reach, 0.001);
                    if (outline || chargeFront) { color = _RimColor.rgb; alpha = _PreviewOutline; }
                    else if (charged) alpha = _PreviewFill;
                    alpha = floor(saturate(alpha) * 8 + 0.5) / 8;
                    clip(alpha - 0.01);
                    return half4(color, alpha);
                }

                // Keep the outer corners soft as the arc wraps around to the flanks.
                float lateral = abs(p.x) / halfWidth;
                float taper = 1 - smoothstep(1 - max(_EdgeTaper, 0.001), 1, lateral);
                half wash = r < _Fronts.x ? _Wash * _WashAlpha * lerp(0.55, 1, noise) : 0;

                // Each band has a hot leading lip and jade body, broken up more toward its tail.
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float front = _Fronts[i];
                    float opacity = _BandAlpha[i];
                    float behind = front - r;
                    if (opacity <= 0.001 || behind < 0 || behind > _Thickness) continue;
                    float t = behind / max(_Thickness, 0.001);
                    if (noise < _Breakup * t) continue;
                    bool lip = t < 0.4;
                    half level = lip ? 1.0 : 0.65;
                    if (opacity * level >= alpha)
                    {
                        color = lip ? _HotColor.rgb : _BodyColor.rgb;
                        alpha = opacity * level;
                    }
                }

                // stepped opacity keeps the pixel-art look instead of smooth gradients.
                alpha = floor(saturate(alpha) * 4 + 0.5) / 4;
                if (alpha <= 0.001 && wash > 0.001)
                {
                    color = _BodyColor.rgb;
                    alpha = floor(wash * 16 + 0.5) / 16;
                }
                alpha *= taper;
                clip(alpha - 0.01);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
