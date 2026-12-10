#ifndef CRESCENDO_FIRE_PROJECTED_SHADOWS_INCLUDED
#define CRESCENDO_FIRE_PROJECTED_SHADOWS_INCLUDED

TEXTURE2D(_CrescendoFireOccluderHeights);
float4 _CrescendoFireLightBounds;
float4 _CrescendoFireLightEmitter;
float4 _CrescendoFireLightReceiver;
float4 _CrescendoFireShadowSettings; // mode, maximum ray steps, height bias, softness
float4 _CrescendoFireShadowSampling; // strength, receiver height above floor, source samples, heightfield resolution
float4 _CrescendoFireSourcePreview; // receiver XZ, preview enabled
float4 _CrescendoFireShadowStyle; // source spread, edge contrast

#include "FireShadowSource.hlsl"

float4 FireRepresentativeSource(float2 receiver, int sampleIndex, bool sweptTrail)
{
    float count = _CrescendoFireShadowSampling.z;
    float offset = count > 1.0 ? 2.0 * (sampleIndex + .5) / count - 1.0 : 0.0;
    return FireSourceAt(receiver, offset, _CrescendoFireShadowStyle.x, _CrescendoFireLightReceiver.y, sweptTrail);
}

// X is visibility with environment and actor casters, Y with environment alone.
float2 FireTraceVisibility(float3 source, float2 receiver)
{
    float2 delta = receiver - source.xy;
    float2 texels = abs(delta) * _CrescendoFireLightBounds.zw * _CrescendoFireShadowSampling.w;
    float footprint = max(texels.x, texels.y);
    if (footprint <= 1.0) return 1.0;

    int steps = min((int)_CrescendoFireShadowSettings.y, (int)ceil(footprint));
    float endpoint = rcp(footprint) * .6;
    float2 originUV = (source.xy - _CrescendoFireLightBounds.xy) * _CrescendoFireLightBounds.zw;
    float2 deltaUV = delta * _CrescendoFireLightBounds.zw;
    float2 blocked = 0.0;
    UNITY_LOOP
    for (int i = 0; i < steps; i++)
    {
        float t = lerp(endpoint, 1.0 - endpoint, (i + .5) / steps);
        float2 uv = originUV + deltaUV * t;
        if (any(uv <= 0.0) || any(uv >= 1.0)) continue;
        float rayHeight = lerp(source.z, _CrescendoFireShadowSampling.y, t) + _CrescendoFireShadowSettings.z;
        float2 heights = SAMPLE_TEXTURE2D_LOD(_CrescendoFireOccluderHeights, sampler_PointClamp, uv, 0).rg;
        float2 obstruction = float2(max(heights.x, heights.y), heights.x) - rayHeight;
        blocked = max(blocked, smoothstep(0.0, max(.001, _CrescendoFireShadowSettings.w), obstruction));
        if (blocked.y >= .999) break;
    }
    return 1.0 - blocked * _CrescendoFireShadowSampling.x;
}

float2 FireProjectedVisibility(float2 receiverLocal, bool sweptTrail)
{
    UNITY_BRANCH
    if (_CrescendoFireShadowSettings.x < .5 || _CrescendoFireShadowSampling.x <= 0.0) return 1.0;

    float2 receiver = mul(_FireLocalToWorld, float4(receiverLocal.x, 0.0, receiverLocal.y, 1.0)).xz;
    float2 visibility = 0.0;
    float2 darkest = 1.0;
    float total = 0.0;
    UNITY_LOOP
    for (int i = 0; i < (int)_CrescendoFireShadowSampling.z; i++)
    {
        float4 source = FireRepresentativeSource(receiverLocal, i, sweptTrail);
        if (source.w <= 0.0) continue;
        float2 distance = receiver - source.xy;
        float weight = rcp(1.0 + dot(distance, distance));
        float2 sampleVisibility = FireTraceVisibility(source.xyz, receiver);
        visibility += sampleVisibility * weight;
        darkest = min(darkest, sampleVisibility);
        total += weight;
    }
    // Keep a readable shadow edge within an extended flame. Contributions from
    // separate volumes still blend independently and can fill the shadow.
    return total > 0.0 ? lerp(visibility / total, darkest, _CrescendoFireShadowStyle.y) : 1.0;
}

#endif
