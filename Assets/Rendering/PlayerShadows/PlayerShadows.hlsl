#ifndef GAME50033_PLAYER_SHADOWS_INCLUDED
#define GAME50033_PLAYER_SHADOWS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// both receivers share cascade selection/filtering; the weapon variant binds its environment-only atlas.
#if defined(_RECEIVE_WEAPON_SHADOWS)
    #define _PlayerShadowMap _WeaponShadowMap
    #define _PlayerWorldToShadow _WeaponWorldToShadow
    #define _PlayerShadowSplitSpheres _WeaponShadowSplitSpheres
    #define _PlayerShadowSplitRadii _WeaponShadowSplitRadii
    #define _PlayerShadowMapSize _WeaponShadowMapSize
    #define _PlayerShadowCascadeCount _WeaponShadowCascadeCount
    #define _PlayerShadowMapAvailable _WeaponShadowMapAvailable
#endif

TEXTURE2D_SHADOW(_PlayerShadowMap);
float4x4 _PlayerWorldToShadow[5];
float4 _PlayerShadowSplitSpheres[4];
float4 _PlayerShadowSplitRadii;
float4 _PlayerShadowMapSize;
int _PlayerShadowCascadeCount;
float _PlayerShadowMapAvailable;

float4 PlayerWorldToShadowCoord(float3 casterPositionWS)
{
    if (_PlayerShadowMapAvailable < 0.5)
        return TransformWorldToShadowCoord(casterPositionWS);
    if (_PlayerShadowMapAvailable > 1.5)
        return float4(0, 0, 0, 0);

    uint cascade = 0;
    if (_PlayerShadowCascadeCount > 1)
    {
        cascade = 4;
        for (uint i = 0; i < (uint)_PlayerShadowCascadeCount; i++)
        {
            float3 offset = casterPositionWS - _PlayerShadowSplitSpheres[i].xyz;
            if (dot(offset, offset) < _PlayerShadowSplitRadii[i]) { cascade = i; break; }
        }
    }
    return float4(mul(_PlayerWorldToShadow[cascade], float4(casterPositionWS, 1.0)).xyz, 0.0);
}

half PlayerMainLightShadow(float4 shadowCoord, float3 positionWS, half4 shadowMask, half4 occlusionProbeChannels)
{
    // unsupported/disabled cameras retain URP's normal shadow reception instead of sampling a previous camera's map.
    if (_PlayerShadowMapAvailable < 0.5)
        return MainLightShadow(shadowCoord, positionWS, shadowMask, occlusionProbeChannels);

    half4 shadowParams = GetMainLightShadowParams();
    half realtimeShadow = 1.0h;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    // availability 2 denotes a valid, empty caster set. retain baked shadows below but skip realtime sampling.
    if (_PlayerShadowMapAvailable < 1.5)
    {
        ShadowSamplingData sampling = GetMainLightShadowSamplingData();
        sampling.shadowmapSize = _PlayerShadowMapSize;
        sampling.shadowOffset0 = _PlayerShadowMapSize.xyxy * float4(-0.5, -0.5, 0.5, -0.5);
        sampling.shadowOffset1 = _PlayerShadowMapSize.xyxy * float4(-0.5, 0.5, 0.5, 0.5);
        realtimeShadow = SampleShadowmap(TEXTURE2D_ARGS(_PlayerShadowMap, sampler_LinearClampCompare),
            shadowCoord, sampling, shadowParams, false);
    }
#endif
#ifdef CALCULATE_BAKED_SHADOWS
    half bakedShadow = BakedShadow(shadowMask, occlusionProbeChannels, shadowParams);
#else
    half bakedShadow = 1.0h;
#endif
    return MixRealtimeAndBakedShadows(realtimeShadow, bakedShadow, GetMainLightShadowFade(positionWS));
}

#if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS) && !USE_CLUSTER_LIGHT_LOOP
// use URP's Forward additional-light indices to find each light's environment-only slices.
#define FILTERED_PUNCTUAL_SHADOWS
TEXTURE2D_SHADOW(_FilteredPunctualShadowMap);
float4x4 _FilteredPunctualWorldToShadow[24];
float4 _FilteredPunctualShadowTiles[24];
// x: Forward light index, y: first atlas slice, z: number of faces
float4 _FilteredPunctualShadowLights[8];
float4 _FilteredPunctualShadowLightPositions[8];
float4 _FilteredPunctualShadowMapSize;
int _FilteredPunctualShadowCount;
static float3 filteredPunctualReceiverWS;

half FilteredPunctualLightShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowMask, half4 occlusionProbeChannels)
{
    UNITY_LOOP
    for (int i = 0; i < _FilteredPunctualShadowCount; i++)
    {
        float4 light = _FilteredPunctualShadowLights[i];
        if (lightIndex != (int)light.x) continue;

        int slice = (int)light.y;
        if (light.z > 1.0)
        {
            // URP's face order, evaluated at the same physical surface as the shadow matrix.
            slice += CubeMapFaceID(filteredPunctualReceiverWS - _FilteredPunctualShadowLightPositions[i].xyz);
        }
        float4 tile = _FilteredPunctualShadowTiles[slice];

        half4 shadowParams = GetAdditionalLightShadowParams(lightIndex);
        half realtimeShadow = 1.0h;
        if (tile.z > 0.0)
        {
            float4 coord = mul(_FilteredPunctualWorldToShadow[slice], float4(filteredPunctualReceiverWS, 1.0));
            if (coord.w > 0.0)
            {
                coord.xyz /= coord.w;
                if (all(coord.xy >= 0.0) && all(coord.xy <= 1.0))
                {
                    ShadowSamplingData sampling = GetAdditionalLightShadowSamplingData(lightIndex);
                    sampling.shadowmapSize = _FilteredPunctualShadowMapSize;
                    sampling.shadowOffset0 = _FilteredPunctualShadowMapSize.xyxy * float4(-0.5, -0.5, 0.5, -0.5);
                    sampling.shadowOffset1 = _FilteredPunctualShadowMapSize.xyxy * float4(-0.5, 0.5, 0.5, 0.5);
                    // keep soft-shadow taps inside this face's tile.
                    float2 margin = _FilteredPunctualShadowMapSize.xy * 4.0;
                    coord.xy = tile.xy + clamp(coord.xy * tile.z, margin, tile.z - margin);
                    realtimeShadow = SampleShadowmap(TEXTURE2D_ARGS(_FilteredPunctualShadowMap, sampler_LinearClampCompare),
                        coord, sampling, shadowParams, false);
                }
            }
        }
#ifdef CALCULATE_BAKED_SHADOWS
        half bakedShadow = BakedShadow(shadowMask, occlusionProbeChannels, shadowParams);
#else
        half bakedShadow = 1.0h;
#endif
        return MixRealtimeAndBakedShadows(realtimeShadow, bakedShadow, GetAdditionalLightShadowFade(positionWS));
    }
    return AdditionalLightShadow(lightIndex, positionWS, lightDirection, shadowMask, occlusionProbeChannels);
}
#endif

#endif
