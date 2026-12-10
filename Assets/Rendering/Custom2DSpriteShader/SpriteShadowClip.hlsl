#ifndef CRESCENDO_SPRITE_SHADOW_CLIP_INCLUDED
#define CRESCENDO_SPRITE_SHADOW_CLIP_INCLUDED

#include "SimpleNoise.hlsl"

half _DissolveAmount;
float4 _NoiseOffset;
float _NoiseScale;
TEXTURE2D(_BossAshMask);
SAMPLER(sampler_BossAshMask);
float4 _BossAshUV;
float _BossAshProgress;

void ClipSpriteShadow(float2 uv)
{
    Alpha(SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).a, _BaseColor, _Cutoff);
    float2 dissolveUV = UNDO_TRANSFORM_TEX(uv, _BaseMap) + _NoiseOffset.xy;
    float dissolveNoise;
    Unity_SimpleNoise_float(dissolveUV, _NoiseScale, dissolveNoise);
    clip(dissolveNoise - lerp(-0.001, 1.0, _DissolveAmount));
    if (_BossAshProgress >= 0)
    {
        float2 ashUV = (dissolveUV - _NoiseOffset.xy) * _BossAshUV.xy + _BossAshUV.zw;
        float ashThreshold = SAMPLE_TEXTURE2D(_BossAshMask, sampler_BossAshMask, ashUV).r;
        clip(ashThreshold - _BossAshProgress - 0.00001);
    }
}

#endif
