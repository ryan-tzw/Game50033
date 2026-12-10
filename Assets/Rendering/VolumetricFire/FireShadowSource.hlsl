#ifndef CRESCENDO_FIRE_SHADOW_SOURCE_INCLUDED
#define CRESCENDO_FIRE_SHADOW_SOURCE_INCLUDED

float2 FireLocalXZ(float2 worldXZ, float floor)
{
    return mul(_FireWorldToLocal, float4(worldXZ.x, floor, worldXZ.y, 1.0)).xz;
}

float4 FireSourceAt(float2 receiver, float offset, float spread, float floor, bool sweptTrail)
{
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
    return float4(world.xz, world.y - floor, 1.0);
}

#endif
