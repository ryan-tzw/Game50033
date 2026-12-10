Shader "Crescendo/Volumetric Fire"
{
    Properties
    {
        [NoScaleOffset] _Noise("3D Noise", 3D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Fire Volume"
            Tags { "LightMode"="CrescendoVolumetricFire" }
            Blend One OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #include "FireFootprint.hlsl"

            TEXTURE2D_X_FLOAT(_CrescendoFireDepth);
            float4 _CrescendoFireGrid;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 local = lerp(_FireBoundsMin.xyz, _FireBoundsMax.xyz, input.positionOS + 0.5);
                output.positionCS = TransformWorldToHClip(mul(_FireLocalToWorld, float4(local, 1)).xyz);
                return output;
            }

            float FlameDensity(float edge)
            {
                float center = lerp(.075, .19, _FireCel.x);
                float feather = lerp(.13, .045, _FireCel.x);
                return smoothstep(center - feather, center + feather, edge);
            }

            float2 SweptFire(float3 p)
            {
                float radius = length(p.xz);
                if (radius > _FireSweepShape.x || p.y < 0.0) return 0;
                float angle = radius < .0001 ? 0 : atan2(p.x, p.z);
                float centrelineDistance, fade;
                float3 footprint = FireSweepVisualFootprint(radius, angle, centrelineDistance, fade);
                float time = _FireFlow.x;
                float celScale = _FireFlow.z / 3.5;
                float2 jet = 0;
                float2 trail = 0;
                if (footprint.x > 0.0 && p.y < _FireJetHeight)
                {
                    float width = _FireSweepShape.y;
                    float y = p.y * (.85 / _FireJetHeight);
                    float axisHeight = .30 + .15 * saturate(radius / _FireSweepShape.x);
                    float radial = length(float2(centrelineDistance, (y - axisHeight) * .92));
                    // the prototype measures from +X; the sweep measures from +Z
                    float noiseAngle = HALF_PI - angle;
                    if (noiseAngle > PI) noiseAngle -= TWO_PI;
                    float3 noisePoint = float3((radius - time * _FireSweepShape.w) * 3.9,
                        y * 5.5 - time * 1.1, noiseAngle * 4.2);
                    float noise = Fbm(noisePoint * celScale);
                    float edge = (width - radial) / max(.24, width) + (noise - .5) * _FireFlow.y * 1.12;
                    jet.x = _FireFlow.w * FlameDensity(edge) * 2.3 * smoothstep(0.0, .20, footprint.x)
                        * smoothstep(0.0, .17, _FireSweepShape.x - radius);
                    jet.y = saturate(.49 + edge * .63 + noise * .32 - y * .12);
                }
                if (fade > 0.0 && footprint.y > 0.0 && p.y < _FireSweepTrail.z * 1.59 * 1.5)
                {
                    float clump = Fbm(float3(p.xz * 3.8, 9.7) * celScale);
                    float height = _FireSweepTrail.z * (.44 + 1.15 * clump) * lerp(.12, 1.0, fade);
                    float fy = p.y / max(.02, height);
                    if (fy < 1.5)
                    {
                        float noise = Fbm(float3(p.x * 5.0, p.y * 5.8 - time * 2.8, p.z * 5.0) * celScale);
                        float edge = .57 + (clump - .5) * 1.60 + (noise - .5) * _FireFlow.y * 1.65 - fy * .83;
                        trail.x = FlameDensity(edge) * _FireSweepTrail.w * fade * smoothstep(0.0, .09, footprint.y);
                        trail.y = saturate(.43 + edge * .72 + noise * .37 - fy * .20);
                    }
                }
                float2 field = jet.x >= trail.x ? jet : trail;
                field.x *= _FireLife.x;
                return field;
            }

            float3 RingFire(float3 p)
            {
                float radius = length(p.xz);
                float behind = radius - _FireRing.x;
                if (behind < 0.0 || p.y < 0.0) return 0;

                float time = _FireFlow.x;
                float celScale = _FireFlow.z / 3.5;
                float boost = FireRingBoost();
                float width = FireRingWidth(boost);
                float ringMask = 1.0 - smoothstep(width * .52, width, behind);
                float patches = 0.0;
                if (_FireEmbers > 0.0 && behind > width && p.y < .45)
                {
                    float crossing = saturate((_FireShape.z - radius) / max(.01, _FireShape.z - _FireLife.y));
                    float scorchAge = max(0.0, _FireRingTiming.y - _FireRingTiming.x * crossing);
                    float clump = Fbm(float3(p.xz * .8, 7.0) * celScale);
                    patches = smoothstep(.65, .84, clump) * _FireEmbers * smoothstep(width, width + .4, behind)
                        * (.7 + .3 * exp(-scorchAge));
                }
                if (max(ringMask, patches) <= .001) return 0;

                float ringHeight = _FireRing.z * (.72 + .52 * Noise(float3(p.xz * 1.8, time * .72))) * (1.0 + .65 * boost);
                float ny = p.y / max(.08, ringHeight);
                if (ny >= 1.6) return 0;

                float noise = Fbm((p * 3.5 - float3(0, time * 2.6, 0)) * celScale);
                float patchNoise = Fbm(float3(p.xz * 1.925, 2.0) * celScale);
                float edge = .43 + (patchNoise - .5) * .66 + (noise - .5) * _FireFlow.y * 1.6 - ny * .95;
                float arenaMask = 1.0;
                if (_FireGroundClip.z > _FireGroundClip.x)
                    arenaMask = smoothstep(0.0, .12, FireArenaDistance(p));
                float density = FlameDensity(edge) * smoothstep(0.0, .09, behind) * arenaMask;
                float ring = ringMask * _FireFlow.w * (1.0 + .3 * boost);
                float sparseFire = patches * .65 * (1.0 - smoothstep(.12, .45, p.y));
                float heat = saturate(.34 + edge * .72 + noise * .40 - ny * .23);
                float emission = _FireRingTiming.z * (1.0 + .45 * boost) * (ringMask < .01 ? .65 : 1.0);
                return float3(density * max(ring, sparseFire) * _FireLife.x, heat, emission);
            }

            float2 FireField(float3 p)
            {
                float mode = _FireShape.x;
                float height = _FireShape.y;
                float radius = _FireShape.z;
                float time = _FireFlow.x;
                float turbulence = _FireFlow.y;
                float noiseScale = _FireFlow.z;
                float edge, heat;
                float y = p.y;

                if (mode > .5 && mode < 1.5)
                {
                    float distance = FirePoolDistance(p.xz);
                    if (distance < 0.0 || y < 0.0) return 0;
                    // fit the lab's pool to the authored Molotov footprint and height
                    float referenceY = y * (.945 / height);
                    float noise = Fbm((p * 3.9 - float3(0, time * 2.7, 0)) * (noiseScale / 3.5));
                    float rise = .65 + .36 * exp(-_FireCel.z * 5.0);
                    float poolEdge = distance / radius + (noise - .53) * turbulence - referenceY / rise;
                    float density = FlameDensity(poolEdge) * 1.5 * _FireLife.x * _FireFlow.w;
                    return float2(density, saturate(.40 + poolEdge * .6 + noise * .32));
                }
                if (mode < .5)
                {
                    float ny = y / (height * lerp(0.65, 1.0, _FireLife.x));
                    if (ny > 1.45 || ny < 0.0) return 0;
                    float2 shift = float2(Noise(float3(3.1, ny * 2.4, time * 0.8)),
                        Noise(float3(17.1, ny * 2.4, time * 0.8))) - 0.5;
                    shift *= turbulence * 0.38 * ny;
                    float profile = 1.0 - pow(saturate(ny), 0.77);
                    float n = Fbm(float3(p.x + shift.x, y * 0.85, p.z + shift.y) * noiseScale - float3(0, time * 2.7, 0));
                    edge = (radius * profile - length(p.xz + shift)) / max(0.25, radius);
                    edge += turbulence * (n - 0.53) * 0.97 - max(0.0, ny - 1.0) * 1.8 - ny * ny * 0.22;
                    heat = 0.25 + edge * 0.9 + n * 0.55 - ny * 0.40;
                }
                else if (mode < 3.5)
                {
                    float along = p.z;
                    float jetLength = _FireShape.w;
                    if (along < 0.0 || along > jetLength || y < 0.0) return 0;
                    if (mode < 2.5)
                    {
                        float s = saturate(along / jetLength);
                        float2 section = FireJetSection(s);
                        float width = section.x;
                        p.x -= section.y;
                        float centerY = height * lerp(0.213, 0.338, s);
                        // Height controls the vertical jet profile independently of lane width.
                        float vertical = (y - centerY) * (2.25 * 1.05 / height);
                        float radial = length(float2(p.x, vertical));
                        float n = Fbm(float3(along * 1.1 - time * 8.0, y * 2.0 - time * 0.9, p.x * 1.7) * noiseScale);
                        edge = (width - radial) / max(0.28, width) + (n - 0.5) * turbulence * 1.25;
                        edge -= max(0.0, s - 0.867) * jetLength * 1.8;
                        heat = 0.48 + edge * 0.66 + n * 0.3 - y * 0.14;
                    }
                    else
                    {
                        float ny = y / (height * 0.34);
                        if (ny > 1.5) return 0;
                        float n = Fbm(p * noiseScale - float3(0, time * 2.8, 0));
                        edge = FireTrailCrossDistance(p.x) / radius + (n - 0.52) * turbulence * 1.2 - ny * 0.92;
                        edge *= smoothstep(0, 0.15, along) * (1.0 - smoothstep(jetLength - 0.25, jetLength, along));
                        heat = 0.48 + edge * 0.66 + n * 0.3 - y * 0.14;
                    }
                }
                else
                {
                    float r = length(p.xz);
                    float inner = _FireLife.y;
                    float ny = y / (height * 0.57);
                    if (r < inner || r > radius || ny < 0.0 || ny > 1.5) return 0;
                    float n = Fbm(p * noiseScale - float3(0, time * 2.6, 0));
                    float patch = Fbm(float3(p.xz * noiseScale * 0.55, 2));
                    edge = 0.43 + (patch - 0.5) * 0.66 + (n - 0.5) * turbulence * 1.6 - ny * 0.95;
                    edge *= smoothstep(inner, inner + 0.12, r) * (1.0 - smoothstep(radius - 0.15, radius, r));
                    heat = 0.36 + edge * 0.75 + n * 0.4 - ny * 0.23;
                }

                return float2(FlameDensity(edge) * _FireLife.x * _FireFlow.w, saturate(heat));
            }

            float3 Palette(float heat)
            {
                float3 color = lerp(_Cool.rgb, _Warm.rgb, smoothstep(0.12, 0.52, heat));
                color = lerp(color, _Hot.rgb, smoothstep(0.45, 0.81, heat));
                return lerp(color, _Core.rgb, smoothstep(0.79, 1.0, heat)) * _FireQuality.z;
            }

            float4 SoftCel(float4 accum)
            {
                if (accum.a < .0001) return accum;

                // choose bands from integrated radiance and optical thickness once per ray
                float3 straight = accum.rgb / accum.a;
                float3 mapped = pow(saturate(1.0 - exp(-straight * 1.18)), .86);
                float heat = saturate((dot(mapped, float3(.23, .68, .09)) - .19) * 1.4);
                float steps = max(2.0, _FireQuality.y) - 1.0;
                float band = saturate(heat * .75 + accum.a * .28 - .09) * steps;
                float t = (floor(band) + smoothstep(.30, .70, frac(band))) / steps;

                float3 color = lerp(float3(.57, .085, .018), float3(.92, .20, .035), smoothstep(0.0, .27, t));
                color = lerp(color, float3(1.0, .43, .055), smoothstep(.23, .53, t));
                color = lerp(color, float3(1.0, .70, .16), smoothstep(.50, .79, t));
                color = lerp(color, float3(1.0, .89, .46), smoothstep(.77, 1.0, t));
                color *= lerp(float3(1.0, 1.0, 1.0), float3(1.0, .86, .66), _FireCel.y);
                // the lab's colours are display values; the fire target stores linear radiance
                color = SRGBToLinear(color) * _FireQuality.z;
                accum.rgb = SRGBToLinear(mapped) * accum.a;

                float cutoff = lerp(.11, .28, _FireCel.x);
                float opacity = smoothstep(cutoff - .15, cutoff + .15, accum.a) * (.70 + .30 * accum.a);
                // mix premultiplied layers so the existing composite still owns the background
                return lerp(accum, float4(color * opacity, opacity), .90);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy * _CrescendoFireGrid.zw;
                float depth = SAMPLE_TEXTURE2D_X_LOD(_CrescendoFireDepth, sampler_PointClamp, uv, 0).r;
                #if UNITY_REVERSED_Z
                    float nearDepth = 1.0;
                    float farDepth = 0.0;
                #else
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                    float farDepth = 1.0;
                    depth = lerp(nearDepth, farDepth, depth);
                #endif
                float3 worldStart = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 worldEnd = ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP);
                float3 worldDirection = normalize(worldEnd - worldStart);
                float3 occluder = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 origin = mul(_FireWorldToLocal, float4(worldStart, 1)).xyz;
                float3 direction = mul((float3x3)_FireWorldToLocal, worldDirection);
                float3 safeDirection = lerp(direction, float3(1e-6, 1e-6, 1e-6), step(abs(direction), 1e-6));
                float3 a = (_FireBoundsMin.xyz - origin) / safeDirection;
                float3 b = (_FireBoundsMax.xyz - origin) / safeDirection;
                float3 entry = min(a, b);
                float3 exit = max(a, b);
                float start = max(0.0, max(max(entry.x, entry.y), entry.z));
                float end = min(dot(occluder - worldStart, worldDirection), min(min(exit.x, exit.y), exit.z));
                if (_FireGroundClip.z > _FireGroundClip.x)
                {
                    float2 clipDirection = worldDirection.xz;
                    clipDirection = lerp(clipDirection, float2(1e-6, 1e-6), step(abs(clipDirection), 1e-6));
                    float2 clipA = (_FireGroundClip.xy - worldStart.xz) / clipDirection;
                    float2 clipB = (_FireGroundClip.zw - worldStart.xz) / clipDirection;
                    float2 clipEntry = min(clipA, clipB);
                    float2 clipExit = max(clipA, clipB);
                    start = max(start, max(clipEntry.x, clipEntry.y));
                    end = min(end, min(clipExit.x, clipExit.y));
                }
                if (end <= start || _FireLife.x <= 0.001) discard;

                float stepLength = (end - start) / _FireQuality.x;
                float4 accum = 0;
                bool closingRing = _FireShape.x > 5.5;
                bool swept = _FireShape.x > 4.5;
                [loop] for (int i = 0; i < 128; ++i)
                {
                    if (i >= _FireQuality.x || accum.a > 0.995) break;
                    float3 samplePosition = origin + direction * (start + (i + 0.5) * stepLength);
                    float3 field;
                    [branch] if (closingRing)
                        field = RingFire(samplePosition);
                    else if (swept)
                        field = float3(SweptFire(samplePosition), 1.0);
                    else
                        field = float3(FireField(samplePosition), 1.0);
                    if (field.x <= 0.0) continue;
                    float alpha = 1.0 - exp(-field.x * stepLength * 3.4);
                    float contribution = (1.0 - accum.a) * alpha;
                    float heat = floor(field.y * 5.0 + .5) / 5.0;
                    accum += contribution * float4(Palette(heat) * field.z, 1.0);
                }
                return SoftCel(accum);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite Fire"
            Tags { "LightMode"="CrescendoFireComposite" }
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CopyFire
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 CopyFire(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Fire Light Field"
            Tags { "LightMode"="CrescendoFireLightField" }
            Blend One One
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LightVert
            #pragma fragment LightFrag
            #pragma multi_compile _ _CRESCENDO_FIRE_ACTOR_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FireFootprint.hlsl"

            #include "FireProjectedShadows.hlsl"

            float4 _CrescendoFireLightNoise; // slow time, fast time, fast weight, local scale
            float3 _CrescendoFireLightOrange, _CrescendoFireLightYellow;

            struct LightVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 localXZ : TEXCOORD0;
            };

            struct LightOutput
            {
                half4 world : SV_Target0;
#ifdef _CRESCENDO_FIRE_ACTOR_SHADOWS
                half4 environment : SV_Target1;
#endif
            };

            float4 LightClip(float2 worldXZ)
            {
                float2 clip = (worldXZ - _CrescendoFireLightBounds.xy) * _CrescendoFireLightBounds.zw * 2.0 - 1.0;
#if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
#endif
                return float4(clip, UNITY_NEAR_CLIP_VALUE, 1.0);
            }

            float FireLightFootprint(float2 p, out bool sweptTrail);

            LightVaryings LightVert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                LightVaryings output;
                UNITY_BRANCH
                if (_CrescendoFireSourcePreview.z > .5)
                {
                    float2 probe = FireLocalXZ(_CrescendoFireSourcePreview.xy);
                    bool sweptTrail;
                    FireLightFootprint(probe, sweptTrail);
                    float4 source = FireRepresentativeSource(probe, instanceID, sweptTrail);
                    output.localXZ = GetQuadTexCoord(vertexID) * 2.0 - 1.0;
                    output.positionCS = source.w > 0.0
                        ? LightClip(source.xy + output.localXZ * .25)
                        : float4(-2.0, -2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                    return output;
                }

                float2 lower = _FireBoundsMin.xz;
                float2 upper = _FireBoundsMax.xz;
                if (_FireShape.x > 5.5)
                {
                    float edge = _FireRing.x + FireRingWidth(FireRingBoost());
                    lower = -edge;
                    upper = edge;
                }
                else if (_FireShape.x > 4.5)
                {
                    float reach = min(_FireSweepShape.x, max(0.0, _FireSweepTiming.x) * _FireSweepShape.w);
                    lower = -reach;
                    upper = reach;
                }

                float falloff = _CrescendoFireLightEmitter.y;
                output.localXZ = lerp(lower - falloff, upper + falloff, GetQuadTexCoord(vertexID));
                float2 worldXZ = mul(_FireLocalToWorld, float4(output.localXZ.x, 0.0, output.localXZ.y, 1.0)).xz;
                output.positionCS = LightClip(worldXZ);
                return output;
            }

            float LightFalloff(float distance)
            {
                return smoothstep(-_CrescendoFireLightEmitter.y, 0.0, distance);
            }

            float FireLightFootprint(float2 p, out bool sweptTrail)
            {
                sweptTrail = false;
                float radius = length(p);
                if (_FireShape.x > 5.5)
                {
                    float width = FireRingWidth(FireRingBoost());
                    float behind = radius - _FireRing.x;
                    float distance = min(behind, width - behind);
                    if (_FireGroundClip.z > _FireGroundClip.x)
                        distance = min(distance, FireArenaDistance(float3(p.x, 0.0, p.y)));
                    return LightFalloff(distance) * saturate(_FireFlow.w);
                }
                if (_FireShape.x > 4.5)
                {
                    float angle = radius < .0001 ? 0.0 : atan2(p.x, p.y);
                    float edge = _FireSweepShape.x - radius;
                    float nearest, fade;
                    float3 footprint = FireSweepVisualFootprint(min(radius, _FireSweepShape.x), angle, nearest, fade);
                    float jet = LightFalloff(min(footprint.x, edge)) * saturate(_FireFlow.w * 2.3);
                    float trail = LightFalloff(min(footprint.y, edge)) * fade
                        * saturate(_FireSweepTrail.w) * _CrescendoFireLightEmitter.z;
                    sweptTrail = trail > jet;
                    return max(jet, trail);
                }
                if (_FireShape.x > 1.5 && _FireShape.x < 3.5)
                {
                    float2 section = FireJetSection(saturate(p.y / _FireShape.w));
                    float crossDistance = _FireShape.x < 2.5
                        ? section.x - abs(p.x - section.y)
                        : FireTrailCrossDistance(p.x);
                    return LightFalloff(min(crossDistance, min(p.y, _FireShape.w - p.y)));
                }
                float radialDistance = FirePoolDistance(p);
                if (_FireShape.x > 3.5) radialDistance = min(radialDistance, radius - _FireLife.y);
                return LightFalloff(radialDistance);
            }

            LightOutput LightFrag(LightVaryings input)
            {
                LightOutput output = (LightOutput)0;
                UNITY_BRANCH
                if (_CrescendoFireSourcePreview.z > .5)
                {
                    output.world = half4(.95, .56, .12, 0.0) * (1.0 - smoothstep(.48, 1.0, length(input.localXZ)));
                    return output;
                }

                bool sweptTrail;
                float coverage = FireLightFootprint(input.localXZ, sweptTrail);
                if (coverage <= 0.0) return output;

                float2 noiseXZ = input.localXZ * _CrescendoFireLightNoise.w + _FireLightSeed;
                float slow = Noise(float3(noiseXZ, _CrescendoFireLightNoise.x));
                float fast = Noise(float3(noiseXZ + 8.7, _CrescendoFireLightNoise.y));
                float flicker = lerp(slow, fast, _CrescendoFireLightNoise.z) * 2.0 - 1.0;
                float warm = Noise(float3(noiseXZ + 17.4, _CrescendoFireLightNoise.x * .63));
                float3 color = lerp(_CrescendoFireLightOrange, _CrescendoFireLightYellow, warm);
                float strength = coverage * _FireLife.x * _CrescendoFireLightEmitter.x *
                    (1.0 + flicker * _CrescendoFireLightEmitter.w);
                float2 visibility = FireProjectedVisibility(input.localXZ, sweptTrail);
                output.world = half4(color * (strength * visibility.x), 0.0);
#ifdef _CRESCENDO_FIRE_ACTOR_SHADOWS
                output.environment = half4(color * (strength * visibility.y), 0.0);
#endif
                return output;
            }
            ENDHLSL
        }
    }
}
