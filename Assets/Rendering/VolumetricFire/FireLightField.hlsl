#ifndef CRESCENDO_FIRE_LIGHT_FIELD_INCLUDED
#define CRESCENDO_FIRE_LIGHT_FIELD_INCLUDED

TEXTURE2D(_CrescendoFireLightField);
float4 _CrescendoFireLightBounds; // world XZ minimum and inverse size
float4 _CrescendoFireLightReceiver; // enabled, floor, height falloff, overlap compression

float3 SampleFireLightField(float3 positionWS)
{
    UNITY_BRANCH
    if (_CrescendoFireLightReceiver.x <= 0.0) return 0.0;

    float2 uv = (positionWS.xz - _CrescendoFireLightBounds.xy) * _CrescendoFireLightBounds.zw;
    if (any(uv <= 0.0) || any(uv >= 1.0)) return 0.0;

    float3 light = SAMPLE_TEXTURE2D_LOD(_CrescendoFireLightField, sampler_LinearClamp, uv, 0).rgb;
    float height = abs(positionWS.y - _CrescendoFireLightReceiver.y);
    light *= exp2(-height * _CrescendoFireLightReceiver.z);
    return light / (1.0 + Max3(light.r, light.g, light.b) * _CrescendoFireLightReceiver.w);
}

#endif
