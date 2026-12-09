Shader "Game50033/Resonance/Layered Aura"
{
    Properties
    {
        _EnergyColor("Energy Color", Color) = (0.62, 0.22, 0.95, 1)
        _Density("Density", Float) = 1
        _LayerOpacity("Layer Opacity", Range(0, 1)) = 0.23
        _Emission("Emission", Float) = 1.15
        _BrightnessBands("Brightness Bands", Float) = 3
        _NoiseScale("Noise Scale", Float) = 1.3
        _FlowSpeed("Flow Speed", Float) = 0.12
        _Turbulence("Turbulence", Float) = 0.8
        _EdgeFalloff("Edge Falloff", Range(0, 1)) = 0.55
        _EdgeDistortionStrength("Edge Distortion Strength", Range(0, 0.35)) = 0
        _EdgeDistortionSpeed("Edge Distortion Speed", Float) = 0.3
        [HideInInspector] _InwardEdgeDistortion("Inward Edge Distortion", Float) = 0
        _BackgroundColor("Background Color", Color) = (0.12, 0.035, 0.22, 1)
        _BackgroundLayerOpacity("Background Layer Opacity", Range(0, 1)) = 0
        _BackgroundVariation("Background Variation", Range(0, 1)) = 0.5
        _MidgroundLayerOpacity("Midground Layer Opacity", Range(0, 1)) = 0
        _MidgroundWidth("Midground Width", Range(0.01, 1)) = 0.4
        _FieldShapeKind("Field Shape Kind", Float) = 0
        _ShapeOriginDirection("Shape Origin And Direction", Vector) = (0, 0, 0, 1)
        _ShapeGeometry("Inner Radius, Outer Radius, Half Angle", Vector) = (0, 1, 3.14159265, 0)
        _ShapeStretch("Stretch Axis, Factor, Inverse", Vector) = (0, 1, 1, 1)
        _Layer("Layer", Float) = 0
        [HideInInspector] _RevFieldColour("Field saturation, current white mix and flow multiplier", Vector) = (1,0.38,1,0)
        [HideInInspector] _RevFlow("REV type, time, strength, distortion", Vector) = (0,0,0,0)
        [HideInInspector] _RevDischarge("REV discharge progress, hue retention, whiteness", Vector) = (0,0,0,0)
        [HideInInspector] _RevDischargeGold("REV discharge gold", Color) = (1,0.88,0.62,1)
        [HideInInspector] _RevGlyph("REV glyph size, opacity, intensity and Burst sampling", Vector) = (12,0,1.2,0)
        [HideInInspector] _RevGlyphMask("Shared REV glyph mask", 2D) = "black" {}
        [HideInInspector] _RevGlyphUV("Glyph mask UV offset and size", Vector) = (0,0,1,1)
        [HideInInspector] _RevGlyphCenter("REV glyph world centre", Vector) = (0,0,0,0)
        [HideInInspector] _RevGlyphSuppression("Glyph suppression strength, radius and softness", Vector) = (0,1.5,0.72,0)
        [HideInInspector] _RevGlyphFlow("Glyph warp, brightness variation, minimum brightness and edge warp", Vector) = (0.3,0.15,0.85,1.5)
        [HideInInspector] _RevOutline("Silhouette opacity, width and threshold", Vector) = (0,1,0.15,0)
        [HideInInspector] _RevFootprint("Footprint opacity, half width, spacing and density", Vector) = (0,0.035,0.27,0.58)
        [HideInInspector] _RevFootprintMotion("Footprint age, min lifetime, max lifetime and seed", Vector) = (0,0.75,1.5,0)
        [HideInInspector] _RevFootprintOrbit("Orbit count, speed and motion mode", Vector) = (22,0.85,0,0)
        [HideInInspector] _RevOrbitFlicker("Orbit flicker minimum and peak brightness", Vector) = (0.18,1.65,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RevGlyphMask);
            SAMPLER(sampler_RevGlyphMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _EnergyColor, _BackgroundColor, _RevDischargeGold;
                float4 _RevFlow, _RevDischarge, _RevGlyph, _RevGlyphCenter, _RevFieldColour;
                float4 _RevGlyphSuppression, _RevGlyphFlow, _RevGlyphUV;
                float4 _RevOutline, _RevFootprint, _RevFootprintMotion, _RevFootprintOrbit, _RevOrbitFlicker;
                float4 _RevPlayback, _RevContact;
                float _BackgroundLayerOpacity, _BackgroundVariation, _MidgroundLayerOpacity, _MidgroundWidth;
                float _Density, _LayerOpacity, _Emission, _BrightnessBands;
                float _EdgeDistortionStrength, _EdgeDistortionSpeed, _InwardEdgeDistortion;
                float _FieldShapeKind;
                float4 _ShapeOriginDirection, _ShapeGeometry, _ShapeStretch;
                float4x4 _FieldWorldToLocal, _RevBodyInverse;
                float4x4 _RepriseFunnelPose;
                float4 _IdentityBody, _RepriseFunnel;
                float _RevIdentityGain, _RevIdentityAge;
                float _NoiseScale, _FlowSpeed, _Turbulence, _EdgeFalloff, _Layer;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screenPosition : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                if (_RepriseFunnel.w > 0)
                    output.positionWS = mul(_RepriseFunnelPose, float4(output.positionWS, 1)).xyz;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.screenPosition = ComputeScreenPos(output.positionCS);
                return output;
            }

            float Hash(float2 p)
            {
                float3 h = frac(float3(p.xyx) * 0.1031);
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float2 FieldWarp(float3 positionWS, out float2 p)
            {
                float time = (lerp(_Time.y, _RevPlayback.x, _RevPlayback.y) + _RevPlayback.w) * _FlowSpeed;
                if (_IdentityBody.x > .5)
                {
                    positionWS = mul(_RevBodyInverse, float4(positionWS, 1)).xyz;
                    if (_RepriseFunnel.w > 0)
                    {
                        // Turn the currents in ellipse space while the field mask retains the beam axis.
                        float2 axis = _RepriseFunnel.xy;
                        float2 side = float2(-axis.y, axis.x);
                        float2 offset = positionWS.xz - _RevGlyphCenter.xz;
                        float2 dimensions = float2(_RepriseFunnel.w, max(_ShapeGeometry.y, .01));
                        float2 local = float2(dot(offset, axis), dot(offset, side)) / dimensions;
                        float si, co;
                        sincos(_RepriseFunnel.z, si, co);
                        local = float2(co * local.x - si * local.y, si * local.x + co * local.y) * dimensions;
                        positionWS.xz = _RevGlyphCenter.xz + axis * local.x + side * local.y;
                    }
                    else if (_RevFlow.x == 4)
                    {
                        float twist = 3.8 * _IdentityBody.w;
                        float si, co;
                        sincos(twist, si, co);
                        float2 offset = positionWS.xz - _RevGlyphCenter.xz;
                        positionWS.xz = _RevGlyphCenter.xz + float2(co * offset.x + si * offset.y, -si * offset.x + co * offset.y);
                    }
                }
                positionWS.xz += (positionWS.xz - _RevGlyphCenter.xz) * _RevPlayback.z;
                float angle = _Layer * 1.73 + 0.4;
                float2 direction = float2(cos(angle), sin(angle));
                p = positionWS.xz * _NoiseScale + float2(17.17, 31.13) * _Layer;
                p += direction * time * (0.85 + 0.07 * _Layer);

                // two broad warp channels and one contour sample, with no octave loop or texture dependencies.
                float2 warp = float2(Noise(p * 0.63 + time * float2(0.11, -0.08)),
                    Noise(p * 0.63 + float2(9.2, 14.7) - time * float2(0.06, 0.09)));
                return warp;
            }

            float ProceduralDistance(float2 offset)
            {
                // undo Guitar's fixed-axis stretch before radial/angular tests, rather than stretching along aim.
                offset -= _ShapeStretch.xy * (dot(offset, _ShapeStretch.xy) * (1 - _ShapeStretch.w));
                if (_FieldShapeKind > 2.5)
                {
                    float2 axis = _ShapeOriginDirection.zw;
                    return length(offset - axis * clamp(dot(offset, axis), -_ShapeGeometry.w, _ShapeGeometry.w))
                        - _ShapeGeometry.y;
                }
                float radius = length(offset);
                if (_FieldShapeKind < 1.5) return radius - _ShapeGeometry.y;

                float inner = _ShapeGeometry.x;
                float outer = _ShapeGeometry.y;
                float halfAngle = _ShapeGeometry.z;
                if (halfAngle >= 3.141592 - 0.000001)
                    return inner > 0 ? max(radius - outer, inner - radius) : radius - outer;

                float2 direction = _ShapeOriginDirection.zw;
                float2 q = float2(abs(dot(offset, float2(direction.y, -direction.x))), dot(offset, direction));
                float2 edge = float2(sin(halfAngle), cos(halfAngle));
                bool insideAngle = q.y >= radius * edge.y;
                // distance to the outer arc, optional inner arc and closest radial segment.
                // reflecting X lets one segment handle both sides, including sectors larger than 180 degrees.
                float distance = insideAngle ? abs(radius - outer) : length(q - edge * outer);
                if (inner > 0)
                    distance = min(distance, insideAngle ? abs(radius - inner) : length(q - edge * inner));
                distance = min(distance, length(q - edge * clamp(dot(q, edge), inner, outer)));
                bool inside = halfAngle > 0 && insideAngle && radius >= inner && radius <= outer;
                return inside ? -distance : distance;
            }

            float FieldEnvelope(float2 uv, float2 warp, float3 positionWS)
            {
                if (_FieldShapeKind > 0.5)
                {
                    float2 local = mul(_FieldWorldToLocal, float4(positionWS, 1)).xz - _ShapeOriginDirection.xy;
                    float distance = ProceduralDistance(local);
                    float radius = _ShapeGeometry.y;
                    if (_EdgeDistortionStrength > 0)
                    {
                        // shared root-local noise affects curved, angular and inner boundaries alike.
                        float edgeTime = lerp(_Time.y, _RevPlayback.x, _RevPlayback.y) * _EdgeDistortionSpeed;
                        float edgeNoise = Noise(local / radius * 1.6 + float2(5.2, 9.7) + edgeTime * float2(0.37, -0.29));
                        // positive distance moves the visual inside the original footprint.
                        float distortion = _InwardEdgeDistortion > 0.5 ? edgeNoise : edgeNoise * 2 - 1;
                        distance += distortion * _EdgeDistortionStrength * radius;
                    }
                    // soften the warped contour from the inside; padded sheets cover outward test-scene motion.
                    return 1 - smoothstep(-_EdgeFalloff * radius, 0, distance);
                }
                // fade through the interior before reaching a quad edge, without drawing a hollow rim.
                float2 edgeUV = uv * 2 - 1;
                float radial = length(edgeUV) + (warp.y - 0.5) * 0.16;
                if (_EdgeDistortionStrength > 0)
                {
                    // shared uv phase keeps neighbouring sheets coherent; the new clock does not use Flow Speed.
                    float edgeTime = lerp(_Time.y, _RevPlayback.x, _RevPlayback.y) * _EdgeDistortionSpeed;
                    float edgeNoise = Noise(edgeUV * 1.6 + float2(5.2, 9.7) + edgeTime * float2(0.37, -0.29));
                    // a slight inward bias leaves room for localized expansion without enlarging the mesh.
                    radial += (edgeNoise - 0.25) * _EdgeDistortionStrength;
                }
                float envelope = 1 - smoothstep(1 - _EdgeFalloff, 1, radial);
                if (_EdgeDistortionStrength > 0)
                {
                    // fade out before the square mesh edge even at peak outward displacement; disabled is exactly legacy.
                    envelope *= 1 - smoothstep(0.9, 1, max(abs(edgeUV.x), abs(edgeUV.y)));
                }
                return envelope;
            }

            float GlowBand(float offset, float width)
            {
                float x = offset / width;
                return exp(-x * x);
            }

            // radial motion follows the HTML study; it lights the existing warped layers from inside.
            float RevFlow(float2 uv, float3 positionWS, float2 warp)
            {
                if (_RevFlow.z <= 0) return 0;

                float2 local = uv * 2 - 1;
                if (_FieldShapeKind > 0.5)
                {
                    local = mul(_FieldWorldToLocal, float4(positionWS, 1)).xz - _ShapeOriginDirection.xy;
                    local -= _ShapeStretch.xy * (dot(local, _ShapeStretch.xy) * (1 - _ShapeStretch.w));
                    local /= max(_ShapeGeometry.y, 0.0001);
                }

                float angle = atan2(local.y, local.x + 0.000001);
                float r = max(0, length(local) + (warp.y - 0.5) * _RevFlow.w);
                float t = _RevFlow.y;
                float kind = _RevFlow.x;
                if (kind < 0.5) // amp
                {
                    float streams = sin(angle * 6 + r * 10 + t * 0.7);
                    float inward = 0.58 * GlowBand(frac(r * 2 + t * 0.63) - 0.5, 0.17);
                    float core = 0.55 * GlowBand(r, 0.30) * (0.65 + 0.35 * sin(t * 3));
                    return (inward + core) * (0.65 + 0.35 * streams * streams);
                }
                if (kind < 1.5) // burst
                {
                    float age = 1.65 * frac(t / 1.65);
                    // Build from zero at the cycle seam. At the authored 1.5x speed this takes 65 ms.
                    const float buildupDuration = 0.0975;
                    float buildup = smoothstep(0, buildupDuration, age);
                    float travel = saturate(age / 0.70);
                    float radius = 0.05 + 1.1 * travel * travel;
                    float life = 1 - smoothstep(0.42, 0.73, age - buildupDuration);
                    float jaggedEdge = 0.06 * sin(angle * 9 + travel * 7) + 0.035 * sin(angle * 17 - travel * 5);
                    float front = GlowBand(r - radius - jaggedEdge * travel, 0.065 + 0.065 * travel)
                        * smoothstep(0.03, 0.16, r);
                    float rays = 0.5 + 0.5 * sin(angle * 11 + sin(angle * 5) * 2.4 + r * 6 - travel * 4);
                    rays *= rays * rays;
                    float trail = GlowBand(r - radius * 0.72, 0.24) * rays * smoothstep(0.07, 0.24, r);
                    return buildup * life * (front * (1.6 + 0.55 * rays) + trail * 1.2);
                }
                if (kind < 2.5) // encore
                {
                    float phase = frac((r - 0.57 * t) / 0.34 + 0.035 * sin(angle * 3 - r * 2));
                    float crest = GlowBand(min(phase, 1 - phase), 0.115);
                    return (0.15 + 1.25 * crest) * smoothstep(0.02, 0.16, r)
                        * (1 - 0.30 * smoothstep(0.72, 1.12, r));
                }
                if (kind < 3.5) // reprise
                {
                    float turn = 0.18 + 0.72 * (0.5 - 0.5 * cos(t * 2.4));
                    return (0.9 * GlowBand(r - turn, 0.1) + 0.28 * GlowBand(r - turn * 0.8, 0.22))
                        * (0.85 + 0.15 * cos(angle * 3 + t * 2));
                }

                // sustain: two slow counter-moving harmonics.
                return 0.27 * (1 + sin(r * 16 - t * 1.5 + sin(angle * 2)))
                    + 0.22 * (1 + cos(r * 10 + t * 1.1 + angle * 2));
            }

            float2 GlyphPosition(float4 screenPosition)
            {
                float2 screen = screenPosition.xy / screenPosition.w;
                float4 centre = ComputeScreenPos(TransformWorldToHClip(_RevGlyphCenter.xyz));
                // screen derivatives measure the pixel size of this pass, including the 640 × 360 target.
                float2 pixel = max(float2(abs(ddx(screen.x)), abs(ddy(screen.y))), 0.00001);
                return (screen - centre.xy / centre.w) / pixel * (14 / max(_RevGlyph.x, 1));
            }

            float GlyphCoverage(float2 glyphPosition)
            {
                if (max(abs(glyphPosition.x), abs(glyphPosition.y)) > 11) return 0;
                bool burst = _RevGlyph.w > 0.5;
                float maskSpan = burst ? 21 : 22;
                float2 uv = glyphPosition / maskSpan + 0.5;
                if (any(uv < 0) || any(uv > 1)) return 0;
                uv = _RevGlyphUV.xy + uv * _RevGlyphUV.zw;
                if (!burst)
                    return SAMPLE_TEXTURE2D_LOD(_RevGlyphMask, sampler_RevGlyphMask, uv, 0).a;

                // keep the Burst mask's four subpixel taps for low-resolution field rendering.
                float tap = 0.25 * 14 / (_RevGlyph.x * maskSpan);
                float coverage = SAMPLE_TEXTURE2D_LOD(_RevGlyphMask, sampler_RevGlyphMask, uv + float2(tap, tap), 0).a
                    + SAMPLE_TEXTURE2D_LOD(_RevGlyphMask, sampler_RevGlyphMask, uv + float2(tap, -tap), 0).a
                    + SAMPLE_TEXTURE2D_LOD(_RevGlyphMask, sampler_RevGlyphMask, uv + float2(-tap, tap), 0).a
                    + SAMPLE_TEXTURE2D_LOD(_RevGlyphMask, sampler_RevGlyphMask, uv + float2(-tap, -tap), 0).a;
                return saturate(coverage * 0.4);
            }

            float OutlineCoverage(Varyings input, float2 warp, float envelope)
            {
                if (_RevOutline.x <= 0) return 0;
                float2 uvX = ddx(input.uv);
                float2 uvY = ddy(input.uv);
                float3 worldX = ddx(input.positionWS);
                float3 worldY = ddy(input.positionWS);
                if (envelope < _RevOutline.z) return 0;

                float minimum = envelope;
                int width = (int)clamp(_RevOutline.y, 1, 4);
                // sample the same warped silhouette at neighbouring pixels, staying inside its visible edge.
                for (int offset = 1; offset <= width; offset++)
                {
                    minimum = min(minimum, FieldEnvelope(input.uv + uvX * offset, warp, input.positionWS + worldX * offset));
                    minimum = min(minimum, FieldEnvelope(input.uv - uvX * offset, warp, input.positionWS - worldX * offset));
                    minimum = min(minimum, FieldEnvelope(input.uv + uvY * offset, warp, input.positionWS + worldY * offset));
                    minimum = min(minimum, FieldEnvelope(input.uv - uvY * offset, warp, input.positionWS - worldY * offset));
                }

                return (1 - step(_RevOutline.z, minimum)) * _RevOutline.x;
            }

            float3 FootprintCoordinates(float2 local)
            {
                // use the unwarped footprint frame shared by the production geometry and angular reveal.
                local -= _ShapeStretch.xy * (dot(local, _ShapeStretch.xy) * (1 - _ShapeStretch.w));
                float outer = _ShapeGeometry.y;
                if (_FieldShapeKind > 2.5)
                {
                    float2 axis = _ShapeOriginDirection.zw;
                    float axial = dot(local, axis);
                    float lateral = dot(local, float2(axis.y, -axis.x));
                    float halfLength = _ShapeGeometry.w;
                    float straight = 2 * halfLength;
                    float cap = PI * outer;
                    float2 tip = float2(lateral, axial - clamp(axial, -halfLength, halfLength));
                    float along;
                    if (axial > halfLength) along = (atan2(lateral, tip.y) + PI * 0.5) * outer;
                    else if (axial < -halfLength) along = cap + straight + (atan2(-lateral, -tip.y) + PI * 0.5) * outer;
                    else along = lateral >= 0 ? cap + halfLength - axial : 2 * cap + straight + halfLength + axial;
                    return float3(length(tip) - outer, along, 0);
                }
                float inner = _FieldShapeKind > 1.5 ? _ShapeGeometry.x : 0;
                float radius = length(local);
                float halfAngle = _ShapeGeometry.z;
                if (_FieldShapeKind < 1.5 || halfAngle >= 3.141591)
                {
                    float angle = atan2(local.y, local.x + 0.000001);
                    if (inner > 0 && abs(radius - inner) < abs(radius - outer))
                        return float3(inner - radius, angle * inner, 1);
                    return float3(radius - outer, angle * outer, 0);
                }

                float2 direction = _ShapeOriginDirection.zw;
                float2 p = float2(dot(local, float2(direction.y, -direction.x)), dot(local, direction));
                float theta = atan2(p.x, p.y + 0.000001);
                float side = theta < 0 ? -1 : 1;
                float2 edge = float2(side * sin(halfAngle), cos(halfAngle));
                float sideCoordinate = clamp(dot(p, edge), inner, outer);
                float sideDistance = length(p - edge * sideCoordinate);
                float arcAngle = clamp(theta, -halfAngle, halfAngle);
                float2 arc = float2(sin(arcAngle), cos(arcAngle));
                float outerDistance = length(p - arc * outer);
                float innerDistance = inner > 0 ? length(p - arc * inner) : 1e6;
                bool inside = abs(theta) <= halfAngle && radius >= inner && radius <= outer;
                float signOfDistance = inside ? -1 : 1;
                if (sideDistance < min(innerDistance, outerDistance))
                    return float3(sideDistance * signOfDistance, sideCoordinate, 2 + step(0, theta));
                if (innerDistance < outerDistance)
                    return float3(innerDistance * signOfDistance, arcAngle * inner, 1);
                return float3(outerDistance * signOfDistance, arcAngle * outer, 0);
            }

            float FootprintLifetime(float2 key)
            {
                float minimum = max(0.08, min(_RevFootprintMotion.y, _RevFootprintMotion.z));
                float maximum = max(minimum, max(_RevFootprintMotion.y, _RevFootprintMotion.z));
                return lerp(minimum, maximum, Hash(key + 8.3));
            }

            float OrbitCoverage(float3 p, float width, float antialias)
            {
                float outer = _ShapeGeometry.y;
                float inner = _ShapeGeometry.x;
                float halfAngle = _ShapeGeometry.z;
                float count = clamp(round(_RevFootprintOrbit.x), 4, 40);
                float perimeter;
                float along;
                if (_FieldShapeKind > 2.5)
                {
                    along = p.y;
                    perimeter = 4 * _ShapeGeometry.w + 6.2831853 * outer;
                }
                else if (_FieldShapeKind < 1.5 || halfAngle >= 3.141591)
                {
                    // a complete annulus has two closed paths, with no radial edges to connect them.
                    float radius = p.z < 0.5 ? outer : inner;
                    along = p.y + 3.14159265 * radius;
                    perimeter = 6.2831853 * radius;
                    count = max(4, round(count * radius / outer));
                }
                else
                {
                    // start on the negative-angle corner, traverse the outer arc, then the
                    // positive side, the reversed inner arc and the negative side back to the start.
                    float outerArc = 2 * halfAngle * outer;
                    float innerArc = 2 * halfAngle * inner;
                    float sideLength = outer - inner;
                    perimeter = outerArc + innerArc + 2 * sideLength;
                    if (p.z < 0.5) along = p.y + halfAngle * outer;
                    else if (p.z < 1.5) along = outerArc + sideLength + halfAngle * inner - p.y;
                    else if (p.z < 2.5) along = outerArc + sideLength + innerArc + p.y - inner;
                    else along = outerArc + outer - p.y;
                }

                float cellLength = max(perimeter, 0.0001) / count;
                float advance = _RevFootprintMotion.x * _RevFootprintOrbit.y;
                float cell = frac((along - advance) / max(perimeter, 0.0001) + _RevFootprintMotion.w) * count;
                float2 key = float2(floor(cell), _RevFootprintMotion.w * 19);
                float tangent = (frac(cell) - lerp(0.34, 0.66, Hash(key + 5.9))) * cellLength;
                float halfLength = min(cellLength * lerp(0.10, 0.19, Hash(key + 12.7)), width * 2.1);
                float halfWidth = width * lerp(0.65, 1.15, Hash(key + 23.2));
                float span = 1 - smoothstep(halfLength * 0.48, halfLength, abs(tangent));
                float stroke = 1 - smoothstep(halfWidth * 0.25, halfWidth + antialias, abs(p.x));
                float brightness = lerp(0.55, 1, Hash(key + 41.3));
                if (_RevFootprintOrbit.z > 1.5)
                {
                    // the spark keeps its moving slot and stays visible during the trough.
                    float phase = frac(_RevFootprintMotion.x / FootprintLifetime(key) + Hash(key + 31.7));
                    float pulse = smoothstep(0.02, 0.10, phase) * (1 - smoothstep(0.14, 0.62, phase));
                    brightness *= lerp(_RevOrbitFlicker.x, _RevOrbitFlicker.y, pulse);
                }
                return saturate(span * stroke * brightness * _RevFootprint.x);
            }

            float FootprintCoverage(float3 world)
            {
                if (_RevFootprint.x <= 0 || _FieldShapeKind < 0.5 || _ShapeGeometry.y <= 0.0001) return 0;

                float2 local = mul(_FieldWorldToLocal, float4(world, 1)).xz - _ShapeOriginDirection.xy;
                float3 p = FootprintCoordinates(local);
                float spacing = max(0.1, _RevFootprint.z);
                float width = max(0.01, _RevFootprint.y);
                float antialias = min(max(fwidth(p.x) * 0.5, 0.001), width);
                if (abs(p.x) > width * 3) return 0;
                if (_RevFootprintOrbit.z != 1) return OrbitCoverage(p, width, antialias);

                float cellPosition = p.y / spacing;
                float2 key = float2(floor(cellPosition), p.z + _RevFootprintMotion.w * 19);
                float age = _RevFootprintMotion.x / FootprintLifetime(key) + Hash(key + 31.7);
                float phase = frac(age);
                key.y += floor(age) * 7.1;

                if (Hash(key + 4.1) >= _RevFootprint.w) return 0;

                float anchor = lerp(0.27, 0.73, Hash(key + 19.4));
                float tangent = (frac(cellPosition) - anchor) * spacing + (phase - 0.5) * width * 0.65;
                float normal = p.x - lerp(-0.50, 0.32, phase) * width;
                float halfLength = spacing * lerp(0.12, 0.26, Hash(key + 12.7));
                float halfWidth = width * lerp(0.65, 1.2, Hash(key + 23.2));
                float shrink = lerp(1, 0.55, phase);
                float span = 1 - smoothstep(halfLength * 0.65, halfLength, abs(tangent) / shrink);
                float stroke = 1 - smoothstep(halfWidth * 0.25, halfWidth + antialias, abs(normal));
                float visibility = smoothstep(0, 0.13, phase) * (1 - smoothstep(0.46, 1, phase));
                float spawnFlicker = 1 + 0.35 * saturate(1 - _RevFootprintMotion.x / 0.22);
                float brightness = lerp(0.6, 1, Hash(key + 41.3));

                return saturate(span * stroke * visibility * brightness * spawnFlicker * _RevFootprint.x);
            }

            void CompositeInk(inout half3 color, inout float alpha, half3 ink, float coverage)
            {
                float baseCoverage = alpha * (1 - coverage);
                alpha = baseCoverage + coverage;
                color = (color * baseCoverage + ink * coverage) / max(alpha, 0.000001);
            }

            half3 FieldTint(half3 tint)
            {
                half peak = max(tint.r, max(tint.g, tint.b));
                half minimum = min(tint.r, min(tint.g, tint.b));
                // preserve hue and peak intensity as saturation approaches the colour limit.
                half saturation = min(_RevFieldColour.x, peak / max(peak - minimum, 0.0001));
                return max(0, lerp(peak.xxx, tint, saturation));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p;
                float2 warp = FieldWarp(input.positionWS, p);
                float2 domainWarp = (warp - 0.5) * _Turbulence * 2;
                float field = Noise(p + domainWarp);
                float ridge = 1 - abs(field * 2 - 1);
                float width = clamp(_Density * 0.1, 0.015, 0.35);
                float currents = smoothstep(1 - width * 2, 1 - width * 0.25, ridge);
                float concentration = smoothstep(0.12, 0.8, warp.x * 0.6 + warp.y * 0.4);
                float lingeringEnergy = _FieldShapeKind > 2.5 ? 0.65 : 1;
                float flow = RevFlow(input.uv, input.positionWS, warp) * _RevFieldColour.z * lingeringEnergy;
                float energy = (currents * 0.9 + 0.08) * concentration;
                energy = energy * lerp(1, 0.72 + flow * 0.85, _RevFlow.z)
                    + flow * _RevFlow.z * (0.10 + 0.12 * concentration);

                float envelope = FieldEnvelope(input.uv, warp, input.positionWS);
                float funnelFront = 0.;
                if (_IdentityBody.x > .5)
                {
                    envelope *= _IdentityBody.y;
                    if (_RevFlow.x == 4 && _FieldShapeKind > .5)
                    {
                        float2 local = mul(_FieldWorldToLocal, float4(input.positionWS, 1)).xz - _ShapeOriginDirection.xy;
                        float phase = 1. - saturate(-ProceduralDistance(local) / max(_ShapeGeometry.y, .05));
                        float front = lerp(1.08, -.08, _IdentityBody.w);
                        envelope *= 1. - smoothstep(front - .06, front + .06, phase);
                    }
                    if (_RepriseFunnel.w > 0)
                    {
                        float2 local = mul(_RevBodyInverse, float4(input.positionWS, 1)).xz - _RevGlyphCenter.xz;
                        float axial = abs(dot(local, _RepriseFunnel.xy)) / _RepriseFunnel.w;
                        float2 beat = saturate((_RevIdentityAge - float2(.025, .145)) / .155);
                        float2 travel = smoothstep(0., 1., beat);
                        float2 offset = (axial - lerp(.95, .10, travel)) / .075;
                        funnelFront = dot(exp(-offset * offset), max(0., sin(PI * beat)));
                    }
                    else if (_RevFlow.x == 3)
                    {
                        float2 local = mul(_RevBodyInverse, float4(input.positionWS, 1)).xz - _RevGlyphCenter.xz;
                        float r = length(local) / max(.1, _ShapeGeometry.y);
                        float a = _RevIdentityAge;
                        float first = smoothstep(.01, .12, a);
                        float second = smoothstep(.12, .28, a);
                        float firstFront = (r - lerp(1., .18, first)) / .11;
                        float secondFront = (r - lerp(.9, .12, second)) / .11;
                        float front = exp(-firstFront * firstFront) * sin(PI * first)
                            + exp(-secondFront * secondFront) * sin(PI * second);
                        energy *= 1. + front * .45;
                    }
                }
                if (_RevContact.z >= 0 && _RevContact.w > 0)
                {
                    float fromContact = length(input.positionWS.xz - _RevContact.xy) / _RevContact.w;
                    float wave = exp(-abs(fromContact - _RevContact.z * 1.4) * 15)
                        * (1 - smoothstep(.5, 1, _RevContact.z));
                    energy *= 1 + wave * 1.1;
                    float fromRelease = length(input.positionWS.xz - _RevGlyphCenter.xz) / _RevContact.w;
                    envelope *= lerp(1, exp(-fromRelease * 3), _RevPlayback.z);
                }
                float alpha = saturate(energy * _LayerOpacity * _EnergyColor.a) * envelope;
                float2 glyphPosition = GlyphPosition(input.screenPosition);
                float suppressionRadius = 14 * _RevGlyphSuppression.y;
                float suppression = _RevGlyphSuppression.x * envelope * (1 - smoothstep(
                    suppressionRadius * (1 - _RevGlyphSuppression.z), suppressionRadius, length(glyphPosition)));

                float bands = max(2, _BrightnessBands) - 1;
                float rawBrightness = saturate(currents + flow * _RevFlow.z * 0.48);
                float brightness = lerp(floor(rawBrightness * bands + 0.5) / bands, rawBrightness, _IdentityBody.z);
                half3 fieldTint = FieldTint(_EnergyColor.rgb);
                // settle the energy toward a steady coloured base while retaining each layer's opacity.
                float emission = lerp(_Emission * lingeringEnergy, 0.60, suppression);
                float calmBrightness = lerp(brightness, 0.39, suppression);
                half3 color = fieldTint * (0.28 + calmBrightness * 0.85) * emission;

                // reuse the broad warp for a diffuse base and the contour for softer connecting concentrations.
                // background colour stays independent of foreground emission, keeping high-emission currents distinct.
                float ambient = lerp(1, 0.35 + 0.65 * (warp.x * 0.6 + warp.y * 0.4), _BackgroundVariation);
                float backgroundAlpha = saturate(_BackgroundLayerOpacity * _BackgroundColor.a * ambient) * envelope;
                half3 backgroundColor = FieldTint(_BackgroundColor.rgb) * lerp(1, 0.7 + 0.3 * warp.y, _BackgroundVariation);
                float broadCurrents = smoothstep(max(0, 1 - width * 2 - _MidgroundWidth), 1 - width * 0.25, ridge);
                float midgroundAlpha = saturate(broadCurrents * concentration * _MidgroundLayerOpacity * _EnergyColor.a) * envelope;
                half3 midgroundColor = fieldTint * 0.48 * emission;

                // composite the noise layers, then carry the same radial motion through their combined colour and opacity.
                float underAlpha = midgroundAlpha + backgroundAlpha * (1 - midgroundAlpha);
                half3 underColor = midgroundColor * midgroundAlpha + backgroundColor * backgroundAlpha * (1 - midgroundAlpha);
                float combinedAlpha = alpha + underAlpha * (1 - alpha);
                half3 combinedColor = (color * alpha + underColor * (1 - alpha)) / max(combinedAlpha, 0.000001);
                float flowLight = saturate(flow * _RevFlow.z);
                half3 flowColor = lerp(fieldTint, half3(1, 1, 1), _RevFieldColour.y * (_IdentityBody.x > .5 ? .25 : 1.));
                combinedColor += flowColor * (flowLight * 0.65 * (1 - suppression));
                combinedAlpha += (1 - combinedAlpha) * envelope * flowLight * 0.24;

                if (_RepriseFunnel.w > 0)
                    CompositeInk(combinedColor, combinedAlpha, lerp(fieldTint, half3(1, .92, .80), .25) * 1.5,
                        saturate(funnelFront * envelope * .78));
                float discharge = _RevDischarge.x;
                half3 flashColor = lerp(_RevDischargeGold.rgb, half3(1, 1, 1), brightness * _RevDischarge.z);
                float dischargeLight = discharge * (1 - suppression);
                combinedColor = lerp(combinedColor * (1 + dischargeLight * 0.25), flashColor,
                    dischargeLight * (1 - _RevDischarge.y));
                combinedAlpha += (1 - combinedAlpha) * envelope * discharge * 0.18;
                if (_RevGlyph.y > 0 && max(abs(glyphPosition.x), abs(glyphPosition.y)) <= 13)
                {
                    // project the same XZ warp used by the energy into the glyph's screen axes.
                    float2 viewWarp = mul((float3x3)UNITY_MATRIX_V, float3(domainWarp.x, 0, domainWarp.y)).xy;
                    float2 offset = viewWarp * (14 * _RevGlyphFlow.x);
                    // Keep the main stroke readable while letting the edges travel further below.
                    offset *= min(1, 3 / max(length(offset), 0.0001));
                    float glyph = GlyphCoverage(glyphPosition + offset);
                    if (_RevGlyphFlow.x > 0 && _RevGlyphFlow.w > 1)
                    {
                        float edgeCoverage = GlyphCoverage(glyphPosition + offset * _RevGlyphFlow.w);
                        glyph = lerp(glyph, edgeCoverage, 0.65 * (1 - smoothstep(0.48, 0.95, glyph)));
                    }

                    float currentLight = lerp(field, saturate(flow), 0.35);
                    float glyphLight = max(_RevGlyphFlow.z, 1 - _RevGlyphFlow.y * (1 - currentLight));
                    half3 glyphColor = lerp(_EnergyColor.rgb, half3(1, 1, 1), 0.65) * (_RevGlyph.z * glyphLight);
                    glyphColor = lerp(glyphColor, flashColor, discharge);
                    CompositeInk(combinedColor, combinedAlpha, glyphColor, glyph * _RevGlyph.y * envelope);
                }

                if (_RevOutline.x > 0 || _RevFootprint.x > 0)
                {
                    half3 outlineColor = lerp(_EnergyColor.rgb, half3(1, 1, 1), 0.20) * 1.15;
                    CompositeInk(combinedColor, combinedAlpha, outlineColor, OutlineCoverage(input, warp, envelope));
                    half3 sparkColor = lerp(_EnergyColor.rgb, half3(1, 1, 1), 0.18) * 1.45;
                    CompositeInk(combinedColor, combinedAlpha, sparkColor, FootprintCoverage(input.positionWS));
                }

                clip(combinedAlpha - 0.001);
                return half4(combinedColor * (_IdentityBody.x > .5 ? _RevIdentityGain : 1.), combinedAlpha);
            }

        ENDHLSL

        Pass
        {
            Name "Energy"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
