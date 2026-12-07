Shader "Game50033/Player Defensive VFX"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Avatar", 2D) = "white" {}
        [HideInInspector] _SpriteRect("Sprite rect", Vector) = (0,0,1,1)
        [HideInInspector] _SpriteUV("Sprite UV", Vector) = (0,0,1,1)
        [HideInInspector] _Pose("Scale, height, stamp, PPU", Vector) = (1,0,0,100)
        [HideInInspector] _Shape("Stroke, glow, flips", Vector) = (1,0,0,0)
        [HideInInspector] _Trace("Outline, check, fill, glow", Vector) = (0,0,0,0)
        [HideInInspector] _Primary("Primary", Color) = (1,1,1,1)
        [HideInInspector] _Secondary("Secondary", Color) = (1,1,1,1)
        [HideInInspector] _ShieldFill("Shield fill", Color) = (0,0,0,1)
    }
    SubShader
    {
        // render with full-resolution avatars, using the original sprite plane for depth.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="AlphaTest+49" "DisableBatching"="True" }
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _SpriteRect, _SpriteUV, _Pose, _Shape, _Trace;
                half4 _Primary, _Secondary, _ShieldFill;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p;
                if (_Pose.z > .5)
                {
                    o.local = v.positionOS.xy * 25;
                    p = o.local * (_Pose.x / 34) + float2(0, _Pose.y);
                }
                else
                {
                    float pad = (max(_Shape.x, _Shape.y) + 2) / _Pose.w;
                    float2 centre = _SpriteRect.xy + .5 * _SpriteRect.zw;
                    o.local = v.positionOS.xy * (.5 * _SpriteRect.zw + pad);
                    p = centre + o.local * _Pose.x;
                }
                float2 scale = float2(length(TransformObjectToWorldDir(float3(1,0,0), false)),
                                      length(TransformObjectToWorldDir(float3(0,1,0), false)));
                float3 pivotVS = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                o.positionCS = TransformWViewToHClip(pivotVS + float3(p * scale, 0));
                float4 depthCS = TransformObjectToHClip(float3(p, 0));
                o.positionCS.z = depthCS.z / depthCS.w * o.positionCS.w;
                return o;
            }

            half4 Over(half4 front, half4 back) { return front + back * (1 - front.a); }
            half4 Ink(half4 color, half coverage)
            {
                half opacity = color.a * coverage;
                return half4(color.rgb * opacity, opacity);
            }

            half SpriteAlpha(float2 local)
            {
                float2 uv = local / _SpriteRect.zw + .5;
                if (any(uv < 0) || any(uv >= 1)) return 0;
                uv = lerp(uv, 1 - uv, _Shape.zw);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(_SpriteUV.xy, _SpriteUV.zw, uv)).a;
            }

            half Spread(float2 local, float radius, bool soft)
            {
                if (radius <= 0) return 0;
                half result = 0;
                [unroll] for (int i = 0; i < 8; ++i)
                {
                    float angle = i * (PI / 4);
                    float2 offset = float2(cos(angle), sin(angle)) * radius;
                    half sampleAlpha = SpriteAlpha(local + offset);
                    result = soft ? result + sampleAlpha * .125 : max(result, sampleAlpha);
                }
                return result;
            }

            float StrokeDistance(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                return length(p - a - ab * saturate(dot(p - a, ab) / max(.0001, dot(ab, ab))));
            }

            float TraceDistance(float2 p, float2 a, float2 b, inout float remaining)
            {
                float dist = length(b - a);
                float trace = saturate(remaining / dist);
                remaining -= dist;
                return trace > 0 ? StrokeDistance(p, a, lerp(a, b, trace)) : 100;
            }

            static const float2 Shield[9] = {
                float2(0,-17), float2(14,-12), float2(12,1), float2(7,9), float2(0,14),
                float2(-7,9), float2(-12,1), float2(-14,-12), float2(0,-17)
            };

            half4 DrawStamp(float2 local)
            {
                float2 p = float2(local.x, -local.y);
                float left = _Trace.x * (2 * (sqrt(221) + sqrt(173) + sqrt(89) + sqrt(74)));
                float stroke = 100;
                float face = -100;
                [unroll] for (int i = 0; i < 8; ++i)
                {
                    float2 a = Shield[i], b = Shield[i+1];
                    float2 edge = normalize(b - a);
                    face = max(face, (p.x - a.x) * edge.y - (p.y - a.y) * edge.x);
                    stroke = min(stroke, TraceDistance(p, a, b, left));
                }
                left = _Trace.y * (sqrt(50) + sqrt(145));
                float check = TraceDistance(p, float2(-6,-1), float2(-1,4), left);
                check = min(check, TraceDistance(p, float2(-1,4), float2(7,-5), left));
                float aa = max(.28, fwidth(p.x) * .55);
                half4 fill = Ink(half4(_ShieldFill.rgb, _ShieldFill.a * _Primary.a),
                    _Trace.z * (1 - smoothstep(-aa, aa, face)));
                half4 glow = Ink(_Primary, _Trace.w * .24 * (1 - smoothstep(1, 6, stroke)));
                half4 outline = Ink(_Primary, 1 - smoothstep(1.15 - aa, 1.15 + aa, stroke));
                half4 tick = Ink(_Secondary, 1 - smoothstep(1.25 - aa, 1.25 + aa, check));
                return Over(tick, Over(outline, Over(fill, glow)));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Pose.z > .5) return DrawStamp(i.local);
                half outside = 1 - SpriteAlpha(i.local);
                half visible = outside * (1 - SpriteAlpha(i.local * _Pose.x));
                half stroke = Spread(i.local, _Shape.x / _Pose.w, false);
                half glow = Spread(i.local, _Shape.y / _Pose.w, true);
                return Over(Ink(_Primary, stroke * visible), Ink(_Secondary, glow * visible));
            }
            ENDHLSL
        }
    }
}
