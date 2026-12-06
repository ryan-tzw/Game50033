#ifndef CRESCENDO_UI_DITHER_INCLUDED
#define CRESCENDO_UI_DITHER_INCLUDED

float _CrescendoUiDecorationTime;

float CrescendoSimplexGradient(float3 cell, float3 delta)
{
    float3 hash = frac(cell * 0.1031);
    hash += dot(hash, hash.yzx + 33.33);
    float index = floor(frac((hash.x + hash.y) * hash.z) * 12);
    float2 signs = float2(frac(index * 0.5), frac(floor(index * 0.5) * 0.5)) * 4 - 1;
    float2 axes = index < 4 ? delta.xy : index < 8 ? delta.xz : delta.yz;
    return dot(signs, axes);
}

float CrescendoSimplexNoise(float3 samplePosition)
{
    // Skew into the simplex lattice, then rank the local axes to find the enclosing tetrahedron.
    float3 cell = floor(samplePosition + dot(samplePosition, float3(1, 1, 1)) / 3);
    float3 d0 = samplePosition - cell + dot(cell, float3(1, 1, 1)) / 6;
    float3 order = step(d0.yzx, d0.xyz);
    float3 reverseOrder = 1 - order.zxy;
    float3 corner1 = min(order, reverseOrder);
    float3 corner2 = max(order, reverseOrder);
    float3 d1 = d0 - corner1 + 1.0 / 6.0;
    float3 d2 = d0 - corner2 + 1.0 / 3.0;
    float3 d3 = d0 - 0.5;

    float4 weight = max(0.6 - float4(dot(d0, d0), dot(d1, d1), dot(d2, d2), dot(d3, d3)), 0);
    weight *= weight;
    float4 gradients = float4(CrescendoSimplexGradient(cell, d0),
        CrescendoSimplexGradient(cell + corner1, d1), CrescendoSimplexGradient(cell + corner2, d2),
        CrescendoSimplexGradient(cell + 1, d3));
    return clamp(40 * dot(weight * weight, gradients), -1, 1);
}

float CrescendoDitherCorner(float2 p, float2 reach, float strength, float seed,
    float pixelSize, float4 Pattern, float4 Motion, float4 Coverage)
{
    float spacing = Pattern.x;
    if (any(p > reach * Pattern.w + spacing))
        return 0;

    // Every fragment of a dot uses the same stationary square-grid centre as its sample.
    float2 cell = round(p / spacing);
    float2 center = cell * spacing;
    float cornerDistance = Coverage.z > 0 ? center.x / reach.x : length(center / reach);
    float baseRadius = Pattern.y * 0.5;
    float radius = baseRadius * (1 - pow(cornerDistance, Pattern.z));
    if (Motion.w > 0.5)
    {
        float2 sampleXY = center / reach * (1.7 * Motion.y) + float2(12.67, seed);
        float time = _CrescendoUiDecorationTime * Motion.z;
        radius += Motion.x * CrescendoSimplexNoise(float3(sampleXY, time));
    }
    radius *= strength;
    if (radius <= 0)
        return 0;

    float aa = pixelSize * 0.5;
    float maximumRadius = max(0.01, spacing * 0.5 - aa);
    radius = min(radius, min(baseRadius, maximumRadius));

    // Keep a stable antialiased footprint for small dots and fade their coverage by area.
    float minimumRadius = min(maximumRadius, Coverage.y * aa);
    float drawRadius = max(radius, minimumRadius);
    float areaFade = saturate(radius / max(drawRadius, aa));
    float opacityFalloff = Coverage.x > 0
        ? pow(saturate(1 - cornerDistance), Coverage.x)
        : 1;
    float distance = length(p - center) - drawRadius;
    return (1 - smoothstep(-aa, aa, distance)) * areaFade * areaFade * opacityFalloff;
}

// Match the inner edge of Painter2D's rounded slanted ribbon.
float CrescendoDitherRibbonMask(float2 p, float2 size, float slant, float border, float aa)
{
    float2 inner = max(size - 2 * border, 0.01);
    p -= border;
    float round = min(inner.y * 0.48, min(inner.x * 0.16, (inner.x - slant) * 0.45));
    float rise = max(0.01, round * inner.y / length(float2(slant, inner.y)));
    float edgeY = min(p.y, inner.y - p.y);
    float corner = 1 - sqrt(saturate(edgeY / rise));
    float inset = round * corner * corner;
    float skew = slant * saturate(p.y / inner.y);
    float edgeX = min(p.x - (slant - skew + inset), inner.x - skew - inset - p.x);
    return smoothstep(0, aa, min(edgeX, edgeY));
}

void CrescendoUiDither_float(float2 UV, float4 Tint, float4 Card, float4 Pattern, float4 Motion, float4 Coverage,
    out float3 Color, out float Alpha)
{
    float2 panelSize = Card.xy;
    float2 p = float2(UV.x, 1 - UV.y) * panelSize;
    float2 reach = max(0.01, min(panelSize * 0.45, Card.zw));
    bool isRibbon = Coverage.z > 0;
    if (isRibbon)
        reach.y = panelSize.y;
    float pixelSize = max(max(fwidth(p.x), fwidth(p.y)), 0.01);

    float top = CrescendoDitherCorner(float2(panelSize.x - p.x, p.y), reach, 1, 7.41,
        pixelSize, Pattern, Motion, Coverage);
    float bottom = CrescendoDitherCorner(float2(p.x, panelSize.y - p.y), reach, 0.75, 21.13,
        pixelSize, Pattern, Motion, Coverage);
    Color = Tint.rgb;
    float mask = isRibbon ? CrescendoDitherRibbonMask(p, panelSize, Coverage.z, Coverage.w, pixelSize) : 1;
    Alpha = Tint.a * max(top, bottom) * mask;
}

#endif
