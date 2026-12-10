#ifndef CRESCENDO_FIRE_PLANAR_CASTER_INCLUDED
#define CRESCENDO_FIRE_PLANAR_CASTER_INCLUDED

// The volume's last presented footprint is bound as globals for its caster draw.
#define _FireWorldToLocal _FirePlanarWorldToLocal
#define _FireLocalToWorld _FirePlanarLocalToWorld
#define _FireShape _FirePlanarShape
#define _FireLife _FirePlanarLife
#define _FireFlow _FirePlanarFlow
#define _FireQuality _FirePlanarQuality
#define _FireGroundClip _FirePlanarGroundClip
#define _FireSweepShape _FirePlanarSweepShape
#define _FireSweepTiming _FirePlanarSweepTiming
#define _FireSweepTrail _FirePlanarSweepTrail
#define _FireJetHeight _FirePlanarJetHeight
#define _FireRing _FirePlanarRing
#define _FireRingTiming _FirePlanarRingTiming
#define CRESCENDO_FIRE_PLANAR_PARAMETERS
float4x4 _FireWorldToLocal, _FireLocalToWorld;
float4 _FireShape, _FireLife, _FireFlow, _FireQuality, _FireGroundClip;
float4 _FireSweepShape, _FireSweepTiming, _FireSweepTrail, _FireRing, _FireRingTiming;
float _FireJetHeight;
float4 _CrescendoFireLightEmitter;
float4 _CrescendoFireLightBounds;
float4 _CrescendoFirePlanarSettings; // floor, minimum source height, maximum throw, max footprint distance

#include "FireFootprint.hlsl"
#include "FireShadowSource.hlsl"
#include "FireLightCoverage.hlsl"

struct FirePlanarAttributes
{
    float3 vertex : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FirePlanarVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
};

FirePlanarVaryings FirePlanarVertex(FirePlanarAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    FirePlanarVaryings output;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    float floor = _CrescendoFirePlanarSettings.x;
    float3 pivot = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
    float2 local = FireLocalXZ(pivot.xz, floor);
    bool sweptTrail;
    FireLightFootprint(local, sweptTrail);
    float4 source = FireSourceAt(local, 0.0, 0.0, floor, sweptTrail);
    if (source.w <= 0.0 && _FireShape.x > 5.5)
    {
        // The nearest ring point may be outside the visible arena during contraction.
        float spread = _CrescendoFireLightEmitter.y;
        float4 a = FireSourceAt(local, -.5, spread, floor, false);
        float4 b = FireSourceAt(local, .5, spread, floor, false);
        source = a.w > 0.0 && (b.w <= 0.0 || distance(pivot.xz, a.xy) < distance(pivot.xz, b.xy)) ? a : b;
    }
    float2 toLight = source.xy - pivot.xz;
    float lightDistance = length(toLight);
    if (source.w <= 0.0 || lightDistance > _CrescendoFirePlanarSettings.w || lightDistance <= .001)
    {
        output.positionCS = float4(-2.0, -2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
        return output;
    }

    float3 world = TransformObjectToWorld(input.vertex);
    float2 normal = TransformObjectToWorldDir(float3(0.0, 0.0, 1.0)).xz;
    float2 facing = toLight / lightDistance;
    // Turn only nearly edge-on cards. The original sprite alpha and in-plane shape stay intact.
    if (dot(normal, normal) > .01)
    {
        normal = normalize(normal);
        facing *= dot(normal, facing) < 0.0 ? -1.0 : 1.0;
        float2 adjusted = normalize(lerp(normal, facing, saturate((.5 - dot(normal, facing)) * 1.5)));
        float2 offset = world.xz - pivot.xz;
        float cosine = dot(normal, adjusted);
        float sine = normal.x * adjusted.y - normal.y * adjusted.x;
        world.xz = pivot.xz + float2(cosine * offset.x - sine * offset.y, sine * offset.x + cosine * offset.y);
    }

    float lightHeight = max(source.z, _CrescendoFirePlanarSettings.y);
    float height = max(0.0, world.y - floor);
    float stretch = height / max(.14, lightHeight - height);
    float2 away = world.xz - source.xy;
    stretch = min(stretch, _CrescendoFirePlanarSettings.z / max(.01, length(away)));
    float2 projected = world.xz + away * stretch;
    float2 clipPosition = (projected - _CrescendoFireLightBounds.xy) * _CrescendoFireLightBounds.zw * 2.0 - 1.0;
#if UNITY_UV_STARTS_AT_TOP
    clipPosition.y = -clipPosition.y;
#endif
    output.positionCS = float4(clipPosition, UNITY_NEAR_CLIP_VALUE, 1.0);
    return output;
}

half4 FirePlanarFragment(FirePlanarVaryings input) : SV_Target
{
    ClipSpriteShadow(input.uv);
    return half4(1.0, 0.0, 0.0, 0.0);
}

#endif
