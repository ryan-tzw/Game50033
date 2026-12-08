Shader "Crescendo/Boss Telegraph"
{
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

            CBUFFER_START(UnityPerMaterial)
                half4 _TelegraphColor;
                float4 _SweepBounds; // minimum and maximum world XZ of a swept box
                float4 _WarningShape; // kind, width or radius, length or opening angle, side edge flag
                float4 _WarningFill; // legacy reveal, opacity, flash, single-pass reveal (1 + progress or 0)
                float4 _FootprintInk; // world border width, world softness, border opacity, fill opacity
                float4 _ConeOpacity; // interior, side, arc, pulse phase
                float4 _ConeBrightness; // interior, side, arc, border pulse strength
                float4 _ConeStroke; // side width, arc width multiplier, softness, interior pulse strength
                float4 _ConeReveal; // filled opacity, leading arc opacity, brightness, width
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 worldXZ : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.worldXZ = world.xz;
                output.uv = input.uv;
                return output;
            }

            float ConeStrokeCoverage(float distance, float width)
            {
                float softness = min(_ConeStroke.z, width);
                return (1 - smoothstep(width - softness, width + max(softness, .0001), distance))
                    * step(.0001, width);
            }

            half4 ConeInk(float radiusFraction, float sideAngle)
            {
                float radius = _WarningShape.y;
                float arcDistance = (1 - radiusFraction) * radius;
                // past a side ray's end, the nearest point on that ray is the cone tip
                float sideDistance = radiusFraction * radius * sin(min(sideAngle, HALF_PI));
                float pulsePhase = _ConeOpacity.w;
                float interiorPulse = 1 + _ConeStroke.w * max(pulsePhase, _WarningFill.z);
                float interiorAlpha = _ConeOpacity.x;
                float2 ink = float2(interiorAlpha * _ConeBrightness.x * interiorPulse, interiorAlpha);

                if (_WarningFill.x > 1)
                {
                    if (_WarningFill.w >= 1)
                    {
                        float progress = _WarningFill.w - 1;
                        float distanceBehindFront = (progress - radiusFraction) * radius;
                        float softness = max(_ConeStroke.z, .0001);
                        float reveal = smoothstep(0, softness, distanceBehindFront);
                        float filledAlpha = lerp(interiorAlpha, _ConeReveal.x, reveal);
                        ink = float2(filledAlpha * _ConeBrightness.x * interiorPulse, filledAlpha);

                        float leadingArc = ConeStrokeCoverage(distanceBehindFront, _ConeReveal.w) * reveal;
                        float2 leadingInk = _ConeReveal.y * float2(_ConeReveal.z, 1);
                        ink = lerp(ink, leadingInk, leadingArc);
                    }
                    float side = ConeStrokeCoverage(sideDistance, _ConeStroke.x) * _WarningShape.w;
                    float arc = ConeStrokeCoverage(arcDistance, _ConeStroke.x * _ConeStroke.y);
                    float borderPulse = 1 + _ConeBrightness.w * pulsePhase;
                    float2 sideInk = _ConeOpacity.y * float2(_ConeBrightness.y * borderPulse, 1);
                    float2 arcInk = _ConeOpacity.z * float2(_ConeBrightness.z * borderPulse, 1);
                    ink = lerp(lerp(ink, sideInk, side), arcInk, arc);
                }
                else
                {
                    // the progressive fill sits over the full footprint without redrawing its outline
                    ink *= .5;
                }

                return half4(_TelegraphColor.rgb * ink.x, ink.y) * _WarningFill.y;
            }

            half4 FillColor(half4 color)
            {
                color.rgb = lerp(color.rgb, lerp(color.rgb, color.rrr, .6) * 1.25, _WarningFill.z);
                return color;
            }

            half4 DefinedFootprint(float edgeDistance, float halfSize, float order, float travel, bool circle)
            {
                // Keep narrow projectile lanes and small circles from becoming all border.
                float width = min(_FootprintInk.x, halfSize * .4);
                float softness = min(_FootprintInk.y, width * .6);
                float rim = 1 - smoothstep(width - softness, width + softness, edgeDistance);
                float4 interior = BossWarningInk(_TelegraphColor, 0);
                interior.rgb *= .55;

                if (_WarningFill.w >= 1)
                {
                    float progress = _WarningFill.w - 1;
                    float reveal = progress >= 1 ? 1 : smoothstep(0, softness, (progress - order) * travel);
                    if (circle) interior = 0;
                    float4 filled = BossWarningInk(FillColor(_TelegraphColor), 0);
                    filled.rgb *= .8;
                    interior = lerp(interior, filled, reveal * _FootprintInk.w);
                }

                float4 border = BossWarningInk(_TelegraphColor, 1) * _FootprintInk.z;
                float coverage = smoothstep(0, softness, edgeDistance);
                return lerp(interior, border, rim) * (coverage * _WarningFill.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float across = abs(uv.y * 2 - 1);
                float order = 0;
                if (_WarningShape.x == 1)
                {
                    float halfWidth = _WarningShape.y * .5;
                    float sideways = abs(uv.x * 2 - 1);
                    float toEnd = min(uv.y, 1 - uv.y) * _WarningShape.z;
                    float edgeDistance = (1 - sideways) * halfWidth;
                    across = _WarningShape.w > .5 ? sideways : max(sideways, saturate(1 - toEnd / halfWidth));
                    if (_WarningShape.w <= .5) edgeDistance = min(edgeDistance, toEnd);
                    if (_SweepBounds.z > _SweepBounds.x)
                    {
                        // the lane's sides and the swept box's world-axis limits form the convex hull.
                        float2 edge = min(input.worldXZ - _SweepBounds.xy, _SweepBounds.zw - input.worldXZ);
                        float nearest = min(edge.x, edge.y);
                        clip(nearest);
                        across = max(sideways, saturate(1 - nearest / halfWidth));
                        edgeDistance = min(edgeDistance, nearest);
                    }
                    order = uv.y;
                    if (_FootprintInk.x > 0)
                        return DefinedFootprint(edgeDistance, halfWidth, order, _WarningShape.z, false);
                }
                else if (_WarningShape.x >= 2)
                {
                    float2 localPoint = uv * 2 - 1;
                    order = length(localPoint);
                    across = order;
                    clip(1 - order);
                    if (_WarningShape.x == 3)
                    {
                        float angle = order > .0001 ? abs(atan2(localPoint.x, localPoint.y)) : 0;
                        float side = _WarningShape.z - angle;
                        if (_WarningShape.z < PI)
                            clip(side);
                        clip(_WarningFill.x - order);
                        return ConeInk(order, side);
                    }
                    if (_FootprintInk.x > 0)
                        return DefinedFootprint((1 - order) * _WarningShape.y, _WarningShape.y, order, _WarningShape.y, true);
                }

                clip(_WarningFill.x - order);
                return BossWarningInk(FillColor(_TelegraphColor), across) * (BossWarningEdge(across) * _WarningFill.y);
            }
            ENDHLSL
        }
    }
}
