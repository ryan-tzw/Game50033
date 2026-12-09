#ifndef CRESCENDO_DISCORDANCE_SPRITE_INCLUDED
#define CRESCENDO_DISCORDANCE_SPRITE_INCLUDED

TEXTURE2D(_DiscordanceSprite);
float4 _SpriteUVX, _SpriteUVY, _SpriteUVBounds;

float DiscordanceSpriteAlpha(float2 local)
{
    float3 localPosition = float3(local, 1);
    float2 uv = float2(dot(_SpriteUVX.xyz, localPosition), dot(_SpriteUVY.xyz, localPosition));
    if (any(uv < _SpriteUVBounds.xy) || any(uv >= _SpriteUVBounds.zw)) return 0;
    return SAMPLE_TEXTURE2D_LOD(_DiscordanceSprite, sampler_PointClamp, uv, 0).a;
}

#endif
