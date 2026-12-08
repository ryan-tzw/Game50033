#ifndef CRESCENDO_BOSS_WARNING_SHADING_INCLUDED
#define CRESCENDO_BOSS_WARNING_SHADING_INCLUDED

float BossWarningEdge(float across)
{
    return 1 - smoothstep(0.68, 1, across);
}

float4 BossWarningInk(float4 color, float across)
{
    float border = smoothstep(0.55, 0.74, across);
    float alpha = color.a * lerp(0.52, 1, border);
    return float4(color.rgb * alpha, alpha);
}

#endif
