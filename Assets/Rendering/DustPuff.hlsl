#ifndef CRESCENDO_DUST_PUFF_INCLUDED
#define CRESCENDO_DUST_PUFF_INCLUDED

float DustPuffOpacity(float2 position, float age, float seed)
{
    float r = length(position);
    float radius = lerp(0.45, 1.0, 1 - pow(1 - age, 2));
    float theta = atan2(position.y, position.x);
    float sector = floor(theta * 2.5 + seed * 7.0);
    float ragged = 0.85 + 0.15 * frac(sin(sector * 12.9898) * 43758.5453);
    if (r > radius * ragged) return 0;
    return pow(1 - age, 1.4) * (r < radius * 0.55 ? 1.0 : 0.6);
}

#endif
