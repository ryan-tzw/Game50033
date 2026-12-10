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

float2 FireLocalXZ(float2 worldXZ)
{
    return mul(_FireWorldToLocal, float4(worldXZ.x, _CrescendoFireLightReceiver.y, worldXZ.y, 1.0)).xz;
}

float4 FireRepresentativeSource(float2 receiver, int sampleIndex, bool sweptTrail)
{
    float count = _CrescendoFireShadowSampling.z;
    float offset = count > 1.0 ? 2.0 * (sampleIndex + .5) / count - 1.0 : 0.0;
    float spread = _CrescendoFireShadowStyle.x;
    float radius = length(receiver);
    float2 radial = radius > .0001 ? receiver / radius : float2(0.0, 1.0);
    float2 tangent = float2(radial.y, -radial.x);
    float2 source = 0.0;
    float height = _FireShape.y * .55;

    if (_FireShape.x > 5.5)
    {
        float ringRadius = _FireRing.x + FireRingWidth(FireRingBoost()) * .34;
        float angle = atan2(radial.x, radial.y) + offset * min(PI, spread / max(radius, .1));
        source = float2(sin(angle), cos(angle)) * ringRadius;
        height = _FireRing.z * .65;
    }
    else if (_FireShape.x > 4.5)
    {
        float duration = sweptTrail ? _FireSweepTrail.x + _FireSweepTrail.y : 0.0;
        float speed = _FireSweepShape.w;
        float high = min(_FireSweepShape.x, _FireSweepTiming.x * speed);
        float low = max(0.0, (_FireSweepTiming.x - _FireSweepTiming.w - duration) * speed);
        if (high <= low) return 0.0;

        float sampleRadius = clamp(radius + offset * spread, low + .001, high);
        float localTime = _FireSweepTiming.x - sampleRadius / speed;
        float latest = clamp(localTime, 0.0, _FireSweepTiming.w);
        float first = max(0.0, localTime - duration);
        float span = max(0.0, latest - first) * _FireSweepTiming.z;
        float pitch = _FireSweepShape.z;
        float angle = atan2(radial.x, radial.y);
        float lag = FireSweepLag(angle, _FireSweepTiming.y + latest * _FireSweepTiming.z, pitch);
        if (lag > span)
            angle += lag - span < pitch - lag ? lag - span : lag - pitch;
        source = float2(sin(angle), cos(angle)) * sampleRadius;
        height = sweptTrail ? _FireSweepTrail.z * .65 : _FireJetHeight * .44;
    }
    else if (_FireShape.x > 3.5)
    {
        float angle = atan2(radial.x, radial.y) + offset * spread / max(radius, .5);
        source = float2(sin(angle), cos(angle)) * clamp(radius, _FireLife.y, _FireShape.z);
    }
    else if (_FireShape.x > 1.5)
    {
        source.y = clamp(receiver.y + offset * spread, 0.0, _FireShape.w);
        float progress = source.y / _FireShape.w;
        bool jet = _FireShape.x < 2.5;
        source.x = jet ? FireJetSection(progress).y : 0.0;
        height = _FireShape.y * (jet ? lerp(.213, .338, progress) : .25);
    }
    else
    {
        source = tangent * (offset * _FireShape.z * .55);
    }

    float3 world = mul(_FireLocalToWorld, float4(source.x, height, source.y, 1.0)).xyz;
    if (_FireGroundClip.z > _FireGroundClip.x &&
        (any(world.xz < _FireGroundClip.xy) || any(world.xz > _FireGroundClip.zw)))
        return 0.0;
    return float4(world.xz, world.y - _CrescendoFireLightReceiver.y, 1.0);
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
