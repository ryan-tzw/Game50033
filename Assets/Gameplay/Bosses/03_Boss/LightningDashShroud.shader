Shader "Game50033/Boss3/Lightning Dash Shroud"
{
    Properties
    {
        [HideInInspector] _CoreColor("Core", Color) = (0.76, 0.93, 1, 1)
        [HideInInspector] _GlowColor("Glow", Color) = (0.05, 0.48, 2, 1)
        [HideInInspector] _Fade("Fade", Float) = 1
        [HideInInspector] _FlowSpeed("Flow Speed", Float) = 3.2
        [HideInInspector] _Release("Release Progress", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="AlphaTest+50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor, _GlowColor;
                float _Fade, _FlowSpeed, _Release;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float x = input.uv.x;
                float y = input.uv.y * 2.0 - 1.0;
                float flow = _Time.y * _FlowSpeed;
                float travel = 1.0 - x;
                // The bow opens quickly at the tip. The wake keeps curving out, all the way to the rear.
                float width = 0.94 * (0.56 * (1.0 - exp(-7.5 * travel)) + 0.44 * pow(travel, 1.75));
                float side = abs(y);
                float across = side / max(width, 0.025);
                float edge = width - side;
                float nose = smoothstep(0.61, 0.95, x);
                float rearFade = smoothstep(0.025, 0.31, x);
                float turbulence = Noise(float2(x * 6.0 + flow, y * 3.0));
                float coverage = smoothstep(-0.025, 0.070, edge) * rearFade;

                // The rim breaks into moving segments downstream. Fade their brightness in place
                // without pulling the contours towards the axis or drawing an end cap.
                float sideSeed = sign(y) * 2.0;
                float rimActivity = smoothstep(0.25, 0.71, Noise(float2(x * 11.0 + flow * 1.4, sideSeed)));
                float rimMask = lerp(rimActivity, 1.0, nose) * rearFade;
                float bend = (Noise(float2(x * 21.0 + flow * 2.2, sideSeed * 3.5)) - 0.5) * (1.0 - nose);
                float rimDistance = abs(edge + bend * width * 0.075);
                float rim = (1.0 - smoothstep(0.012, 0.080, rimDistance)) * rimMask;
                float rimCore = (1.0 - smoothstep(0.006, 0.026, rimDistance)) * rimMask;

                // Sample across the same expanding profile so each strand fans out with the rim.
                float bands = across * 4.0;
                float lane = floor(bands);
                float strandDistance = abs(frac(bands + bend * 0.34) - 0.5);
                float strands = (1.0 - smoothstep(0.035, 0.22, strandDistance));
                strands *= smoothstep(0.23, 0.70, Noise(float2(x * 5.8 + flow * 1.7, lane + sideSeed * 4.0)));
                strands *= coverage * (1.0 - nose) * smoothstep(0.08, 0.24, width);

                float body = coverage * (0.038 + turbulence * 0.060);
                float glow = body + rim * 0.77 + strands * 0.61;
                float hot = rimCore * 0.59 + strands * 0.21;
                half3 colour = _GlowColor.rgb * glow + _CoreColor.rgb * hot;
                float alpha = saturate(body + rim * 0.35 + rimCore * 0.28 + strands * 0.24);
                half4 comet = half4(colour, alpha) * (1.0 - smoothstep(0.95, 1.0, abs(y)));
                if (_Release <= 0.0) return comet;

                float2 radial = input.uv * 2.0 - 1.0;
                float angular = atan2(radial.y, radial.x);
                float2 angularUV = float2(cos(angular), sin(angular));
                float wobble = (Noise(angularUV * 7.0 + flow * 0.23) - 0.5) * 0.14;
                float distanceToRim = length(radial) - 0.76 - wobble;
                float gaps = Noise(angularUV * 5.0 + float2(flow * 0.29, 2.1));
                float breakup = lerp(0.04, 0.70, smoothstep(0.22, 1.0, _Release));
                float liveArc = smoothstep(breakup, breakup + 0.14, gaps);
                float shell = (1.0 - smoothstep(0.01, 0.11, abs(distanceToRim))) * liveArc;
                float arcCore = (1.0 - smoothstep(0.008, 0.035, abs(distanceToRim))) * liveArc;

                // Small arcs and sparks separate from the main shell as the ring breaks up.
                float arcPhase = angular / 6.2831853 + 0.5;
                float sector = floor(arcPhase * 24.0);
                float sparkSeed = Hash(float2(sector, 9.3));
                float sparkAngle = abs(frac(arcPhase * 24.0) - (0.2 + sparkSeed * 0.6));
                float sparkRadius = 0.76 + lerp(0.03, 0.19, sparkSeed) * _Release;
                float spark = (1.0 - smoothstep(0.015, 0.061, abs(length(radial) - sparkRadius)))
                    * (1.0 - smoothstep(0.06, 0.24, sparkAngle));
                spark *= smoothstep(0.1, 0.45, _Release) * smoothstep(0.34, 0.64, sparkSeed);
                half4 ring = half4(_GlowColor.rgb * (shell * 0.81 + spark * 0.51)
                    + _CoreColor.rgb * (arcCore * 0.83 + spark * 0.59),
                    saturate(shell * 0.41 + arcCore * 0.34 + spark * 0.43));
                return lerp(comet, ring, smoothstep(0.0, 0.32, _Release)) * _Fade;
            }
            ENDHLSL
        }
    }
}
