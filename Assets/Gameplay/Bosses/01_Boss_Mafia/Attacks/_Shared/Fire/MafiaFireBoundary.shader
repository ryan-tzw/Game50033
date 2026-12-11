Shader "Crescendo/Mafia Fire Boundary"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Rendering/VolumetricFire/FireSweep.hlsl"

        #include "Assets/Rendering/BossWarningShading.hlsl"

        TEXTURE2D_X_FLOAT(_CrescendoFireDepth);
        float4 _CrescendoFireGrid;
        CBUFFER_START(UnityPerMaterial)
            float4 _Footprint; // kind, extent, inner radius
            float4 _Boundary; // rim width, fill, warning progress, outline-only
            float4 _Arena, _Scorch;
            float _ScorchOpacity;
            float4 _ScorchCharcoal, _ScorchAsh;
            float4 _ScorchSurface; // noise scale, contrast, heat intensity, cooling in contraction units
            float4 _ScorchDetails; // ember density, fissure density
            float4 _TelegraphColor;
            float4 _FireSweepShape, _FireSweepTiming, _FireSweepTrail;
        CBUFFER_END

        struct Attributes { float3 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 footprint : TEXCOORD0; float2 world : TEXCOORD1; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS);
            output.footprint = input.positionOS.xz;
            output.world = TransformObjectToWorld(input.positionOS).xz;
            return output;
        }

        bool IsExterior() { return _Footprint.x > .5 && _Footprint.x < 1.5; }

        float2 EvaluateBoundary(Varyings input)
        {
            float2 p = input.footprint;
            float radius = length(p);
            float edge = _Footprint.y - radius;
            float order = radius / _Footprint.y;
            if (_Footprint.x > 1.5)
            {
                float angle = radius < .0001 ? 0 : atan2(p.x, p.y);
                if (_Boundary.z >= 0.0)
                {
                    float lag = FireSweepLag(angle, _FireSweepTiming.y, _FireSweepShape.z);
                    edge = min(edge, _FireSweepShape.y - FireSweepLaneDistance(radius, lag, _FireSweepShape.z));
                }
                else
                {
                    float3 sweep = EvaluateFireSweep(radius, angle, _FireSweepShape, _FireSweepTiming, _FireSweepTrail);
                    edge = max(sweep.x, sweep.y);
                }
            }
            else if (IsExterior())
            {
                edge = radius - _Footprint.z;
                order = (_Footprint.y - radius) / max(.001, _Footprint.y - _Footprint.z);
            }

            if (_Arena.z > _Arena.x)
            {
                float2 arenaEdge = min(input.world - _Arena.xy, _Arena.zw - input.world);
                float wallDistance = min(arenaEdge.x, arenaEdge.y);
                // Clip the ring to the playable floor without treating the wall as a danger rim.
                if (IsExterior()) clip(wallDistance);
                else edge = min(edge, wallDistance);
            }
            return float2(edge, order);
        }
        float RimCoverage(float edge)
        {
            float across = abs(edge * 2 / _Boundary.x - 1);
            return BossWarningEdge(across);
        }

        float ScorchHash(float2 cell)
        {
            float3 p = frac(cell.xyx * float3(.1031, .1030, .0973));
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float ScorchNoise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(ScorchHash(cell), ScorchHash(cell + float2(1, 0)), f.x),
                lerp(ScorchHash(cell + float2(0, 1)), ScorchHash(cell + 1.0), f.x), f.y);
        }

        float ScorchAge(float radius)
        {
            // Linear contraction makes the radial crossing time independent of frame rate.
            float crossing = saturate((_Scorch.x - radius) / max(.001, _Scorch.x - _Scorch.y));
            return _Scorch.z - crossing;
        }

        float3 ScorchColor(float2 world, float fresh)
        {
            // Anchor every octave and detail to the pavement. Time only changes their brightness.
            float2 p = world * _ScorchSurface.x;
            float broad = ScorchNoise(p);
            float detail = ScorchNoise(p * 3.3 + 19.2);
            float grit = ScorchHash(floor(world * 17.0));
            float ash = saturate((broad * .70 + detail * .24 + grit * .06 - .5) * _ScorchSurface.y + .5);
            float3 burnt = lerp(_ScorchCharcoal.rgb, _ScorchAsh.rgb, ash);

            float fissureNoise = ScorchNoise(p * 5.5 + detail * .65);
            float fissure = 1.0 - smoothstep(.012, .045, abs(fissureNoise - .5));
            float fissureDensity = _ScorchDetails.y * lerp(.65, 1.45, fresh);
            fissure *= smoothstep(1.0 - fissureDensity, 1.08 - fissureDensity, ScorchNoise(p * 2.4 + 57.1));

            float2 emberGrid = world * 5.0;
            float2 cell = floor(emberGrid);
            float seed = ScorchHash(cell + 11.2);
            float2 centre = .29 + .42 * float2(ScorchHash(cell + 2.7), ScorchHash(cell + 6.4));
            float cluster = smoothstep(.44, .73, ScorchNoise((cell + centre) * (_ScorchSurface.x * .46) + 73.1));
            float density = saturate(_ScorchDetails.x * cluster * lerp(.9, 1.9, fresh));
            float size = lerp(.16, .27, fresh) * lerp(.8, 1.05, cluster);
            float ember = (1.0 - smoothstep(size * .45, size, length(frac(emberGrid) - centre)))
                * (1.0 - smoothstep(density * .8, max(.0001, density), seed + .0001));
            float flicker = .7 + .3 * sin(_Time.y * (3.0 + seed * 2.0) + seed * 37.0);
            float3 heat = fresh * lerp(.25, 1.0, detail) * float3(.13, .033, .009)
                + lerp(.10, 1.0, fresh) * fissure * float3(.32, .075, .010)
                + lerp(.26, 1.0, fresh) * ember * flicker * float3(.58, .14, .014);
            return burnt + heat * _ScorchSurface.z;
        }

        float3 ShowcaseScorchColor(Varyings input, out float fresh)
        {
            fresh = 1.0 - smoothstep(0.0, .38, ScorchAge(length(input.footprint)));
            float2 cell = floor(input.world * 17.0);
            float fleck = frac(sin(dot(cell, float2(91.27, 23.43))) * 43758.55);
            float3 charred = lerp(float3(.025, .020, .016), float3(.073, .051, .033), fleck);
            return lerp(charred, float3(.14, .066, .026), fresh * .60);
        }

        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Footprint.x > 3.5)
                {
                    float radius = length(input.footprint) / _Footprint.y;
                    float edge = .83 + (ScorchNoise(input.world * 3.8) - .5) * .24;
                    float coverage = 1.0 - smoothstep(edge - .23, edge, radius);
                    clip(coverage - .001);
                    float warmth = .35 * (1.0 - smoothstep(.06, .65, radius));
                    return half4(ScorchColor(input.world, warmth), coverage * _ScorchOpacity);
                }

                if (_Footprint.x > 2.5)
                {
                    float radius = length(input.footprint);
                    float behind = radius - _Footprint.z;
                    clip(behind);
                    float2 outside = max(0.0, max(_Arena.xy - input.world, input.world - _Arena.zw));
                    float feather = 1.0 - smoothstep(0.0, max(.001, _Footprint.w), length(outside));
                    clip(feather - .0001);
                    float fresh = 1.0 - smoothstep(0.0, max(.001, _ScorchSurface.w), ScorchAge(radius));
                    float3 color = ScorchColor(input.world, fresh);
                    float alpha = _ScorchOpacity * feather * smoothstep(0.0, .12, behind)
                        * saturate(_Scorch.w * (1.0 + fresh * .147));
                    return half4(color, alpha);
                }

                float2 boundary = EvaluateBoundary(input);
                float edge = boundary.x;
                clip(edge);
                if (_Boundary.w > .5)
                {
                    float angle = atan2(input.footprint.x, input.footprint.y);
                    clip(frac(angle * (44.0 / TWO_PI)) - .32);
                    clip(_Boundary.x - edge);
                    float4 ink = BossWarningInk(_TelegraphColor, .74);
                    return half4(ink.rgb / max(.001, ink.a), ink.a * RimCoverage(edge));
                }

                bool warning = _Boundary.z >= 0.0;
                if (warning)
                {
                    float across = 1 - saturate(edge / (_Boundary.x * 4.0));
                    float4 ink = BossWarningInk(_TelegraphColor, across);
                    float flash = smoothstep(.89, 1.0, _Boundary.z);
                    float interior = _Boundary.y + (boundary.y <= _Boundary.z ? .15 + flash * .13 : 0);
                    float alpha = ink.a * (edge < _Boundary.x ? 1.0 : interior);
                    return half4(_TelegraphColor.rgb, alpha);
                }
                if (edge < _Boundary.x) return half4(1, .12, .17, .76 * RimCoverage(edge));
                if (IsExterior() && !warning)
                {
                    // The showcase combines scorch and the ring in one mesh.
                    clip(_Scorch.w - .0001);
                    float fresh;
                    float3 ash = ShowcaseScorchColor(input, fresh);
                    return half4(ash, _Scorch.w * (.54 + fresh * .17));
                }
                float band = floor(saturate(edge / (_Boundary.x * 8.0)) * 5.0) / 5.0;
                float alpha = _Boundary.y * (1.0 - band * .32);

                float3 color = lerp(float3(.86,.12,.19), float3(.64,.035,.065), band);
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="CrescendoFireRim" }
            Blend One OneMinusSrcAlpha
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Rim

            half4 Rim(Varyings input) : SV_Target
            {
                clip(2.5 - _Footprint.x);
                clip(-.0001 - max(_Boundary.z, _Boundary.w > .5 ? 0.0 : -1.0));
                float edge = EvaluateBoundary(input).x;
                clip(edge);
                clip(_Boundary.x - edge);
                float2 uv = input.positionCS.xy * _CrescendoFireGrid.zw;
                float depth = SAMPLE_TEXTURE2D_X_LOD(_CrescendoFireDepth, sampler_PointClamp, uv, 0).r;
                #if UNITY_REVERSED_Z
                    clip(input.positionCS.z - depth);
                #else
                    clip(depth - input.positionCS.z);
                #endif
                float alpha = .68 * RimCoverage(edge);
                return half4(alpha * float3(1, .12, .17), alpha);
            }
            ENDHLSL
        }
    }
}
