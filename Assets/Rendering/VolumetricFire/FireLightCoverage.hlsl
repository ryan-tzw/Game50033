#ifndef CRESCENDO_FIRE_LIGHT_COVERAGE_INCLUDED
#define CRESCENDO_FIRE_LIGHT_COVERAGE_INCLUDED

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

#endif
