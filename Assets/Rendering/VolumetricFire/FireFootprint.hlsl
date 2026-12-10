#ifndef CRESCENDO_FIRE_FOOTPRINT_INCLUDED
#define CRESCENDO_FIRE_FOOTPRINT_INCLUDED

#include "FireSweep.hlsl"

#ifndef CRESCENDO_FIRE_PLANAR_PARAMETERS
TEXTURE3D(_Noise);
SAMPLER(sampler_Noise);

CBUFFER_START(UnityPerMaterial)
    float4x4 _FireWorldToLocal, _FireLocalToWorld;
    float4 _FireBoundsMin, _FireBoundsMax;
    float4 _FireGroundClip, _FireShape, _FireFlow, _FireLife, _FireQuality;
    float4 _FireCel; // silhouette sharpness, palette warmth, pool age
    float4 _FireSweepShape, _FireSweepTiming, _FireSweepTrail, _FireRing;
    float4 _FireRingTiming; // spread duration, elapsed, emission
    float _FireJetHeight, _FireEmbers, _FireLightSeed;
    float4 _Cool, _Warm, _Hot, _Core;
CBUFFER_END

float Noise(float3 p)
{
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (floor(p) + f + 0.5) / 32.0, 0).r;
}

float Fbm(float3 p)
{
    return Noise(p) * 0.57 + Noise(p * 2.03 + float3(9.1, 3.2, 11.8)) * 0.28
        + Noise(p * 4.1 + float3(4.7, 19.1, 8.3)) * 0.15;
}

#endif // CRESCENDO_FIRE_PLANAR_PARAMETERS

float FirePoolDistance(float2 localXZ)
{
    return _FireShape.z - length(localXZ);
}

float2 FireJetSection(float progress)
{
    float radius = _FireShape.z;
    float width = lerp(_FireQuality.w >= 0.0 ? _FireQuality.w : radius * .113, radius, progress);
    float shift = sin(progress * _FireLife.w * PI) * _FireLife.z;
    return float2(width, shift);
}

float FireTrailCrossDistance(float localX)
{
    return _FireShape.z - abs(localX);
}

float3 FireSweepVisualFootprint(float radius, float angle, out float centrelineDistance, out float fade)
{
    float4 fadingTrail = _FireSweepTrail;
    fadingTrail.x += fadingTrail.y;
    float3 footprint = EvaluateFireSweep(radius, angle, _FireSweepShape, _FireSweepTiming, fadingTrail, centrelineDistance);
    float remaining = fadingTrail.x - footprint.z;
    fade = _FireSweepTrail.y > .001 ? smoothstep(0.0, _FireSweepTrail.y, remaining) : step(.001, remaining);
    return footprint;
}

float FireArenaDistance(float3 localPosition)
{
    float2 worldXZ = mul(_FireLocalToWorld, float4(localPosition, 1.0)).xz;
    float2 fromWalls = min(worldXZ - _FireGroundClip.xy, _FireGroundClip.zw - worldXZ);
    return min(fromWalls.x, fromWalls.y);
}

float FireRingBoost()
{
    return smoothstep(0.0, .5, _FireRingTiming.y) * (1.0 - _FireRing.w);
}

float FireRingWidth(float boost)
{
    return _FireRing.y * (1.0 + .28 * boost);
}

#endif
