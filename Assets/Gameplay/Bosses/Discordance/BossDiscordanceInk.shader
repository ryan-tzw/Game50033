Shader "Crescendo/Boss Discordance Ink"
{
    Properties
    {
        [HideInInspector] [NoScaleOffset] _DiscordanceSprite ("Discordance sprite", 2D) = "white" {}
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
            #include "BossDiscordanceSprite.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _InkTint;
                float4 _InkImpression, _InkOffset, _InkScale, _SpritePivot, _OutlineWidth, _ImpactControls;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };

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
                    if (_InkImpression.w > 1.5)
                        output.uv.xy = input.positionOS.xy;
                }
                else if (input.uv.z > .5)
                {
                    // Radiance and impact stay camera-facing, but test depth above the
                    // arena surface so the floor doesn't clip the artwork at camera tilt.
                    float3 world = TransformObjectToWorld(input.positionOS);
                    float3 ray = GetWorldSpaceViewDir(world);
                    if (abs(ray.y) > .0001)
                    {
                        float3 ground = world + ray * ((_ImpactControls.w - world.y) / ray.y);
                        float4 depthCS = TransformWorldToHClip(ground);
                        output.positionCS.z = depthCS.z / depthCS.w * output.positionCS.w;
                    }
                }
                return output;
            }

            float3 InkColor(float3 color)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                    return SRGBToLinear(color);
                #else
                    return color;
                #endif
            }

            float FieldHash(float x) { return frac(sin(x * 127.1 + 19.3) * 43758.5453); }

            float FieldNoise(float2 p)
            {
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                float k = dot(floor(p), float2(1, 57));
                return lerp(lerp(FieldHash(k), FieldHash(k + 1), f.x),
                    lerp(FieldHash(k + 57), FieldHash(k + 58), f.x), f.y);
            }

            void OverImpact(inout float4 ink, float3 color, float alpha)
            {
                alpha = saturate(alpha);
                ink = float4(color * alpha, alpha) + ink * (1 - alpha);
            }

            float4 Impact(float2 q, float age, float strength)
            {
                float2 p = float2(q.x, q.y / .73);
                float radial = length(p);
                float2 direction = p / max(radial, .001);
                float edgeNoise = FieldNoise(direction * 3.2 + float2(5.2 + age * .42, 9.7 - age * .35));
                float edgeFine = FieldNoise(direction * 6.1 + float2(12.7 - age * .25, 4.1 + age * .30));
                float radius = .57 + (1 - pow(1 - age, 1.65)) * 2.22 * _ImpactControls.x;
                float boundary = radius * (1 + (edgeNoise - .5) * .19 + (edgeFine - .5) * .065);
                float sd = radial - boundary;
                float fade = (1 - smoothstep(-.012, .022, sd)) * smoothstep(0, .040, age)
                    * pow(1 - age, .70) * strength * _ImpactControls.y;
                float r = saturate(radial / boundary);
                float angle = atan2(direction.y, direction.x + .00001);
                float spokes = pow(max(0, cos(angle * 7 + .23 * sin(angle * 3))), 5) * .72
                    + pow(max(0, cos(angle * 14 + .55)), 9) * .28;
                spokes *= smoothstep(.12, .38, r) * (1 - smoothstep(.88, 1, r));
                float front = r - (.34 + .49 * age);
                float trail = r - (.13 + .40 * age);
                float4 ink = 0;
                OverImpact(ink, lerp(float3(.54, .23, .81), float3(.75, .43, .94), r * .45), fade * .50);
                OverImpact(ink, float3(.79, .49, .98), fade * spokes * .49 * _ImpactControls.z);
                OverImpact(ink, float3(.33, .11, .52), fade * exp(-trail * trail / .013) * .46 * _ImpactControls.z);
                OverImpact(ink, float3(.87, .62, 1), fade * exp(-front * front / .0055) * .51 * _ImpactControls.z);
                OverImpact(ink, float3(.31, .10, .49), fade * smoothstep(-.11, -.040, sd) * .73);
                OverImpact(ink, float3(.86, .59, 1), fade * smoothstep(-.052, -.016, sd) * .90);
                return float4(InkColor(ink.rgb / max(.00001, ink.a)) * ink.a, ink.a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                if (_InkImpression.w > 1.5)
                {
                    float2 local = input.uv.xy;
                    float expanded = 0;
                    UNITY_UNROLL for (int i = 0; i < 12; i++)
                    {
                        float angle = i * (TWO_PI / 12);
                        float2 offset = float2(cos(angle), sin(angle)) * _OutlineWidth.xy;
                        expanded = max(expanded, DiscordanceSpriteAlpha(local + offset));
                    }
                    color.a *= saturate(expanded - DiscordanceSpriteAlpha(local));
                }
                else if (_InkImpression.w > .5)
                    color.a *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).a;
                else if (input.uv.z > 1.5)
                    return Impact(input.uv.xy, input.uv.w, color.a);
                else if (input.uv.z > .5)
                {
                    float field = 1 - smoothstep(.28, 1.22, length(input.uv.xy));
                    color.a *= field * .10 * input.uv.w;
                    color.rgb = InkColor(lerp(float3(.26, .08, .43), float3(.67, .30, .92), field));
                }
                color.a = saturate(color.a);
                return half4(color.rgb * color.a, color.a);
            }
            ENDHLSL
        }
    }
}
