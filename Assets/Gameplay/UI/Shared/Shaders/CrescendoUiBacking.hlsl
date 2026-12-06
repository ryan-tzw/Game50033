#ifndef CRESCENDO_UI_BACKING_INCLUDED
#define CRESCENDO_UI_BACKING_INCLUDED

float _CrescendoUiDecorationTime;

float CrescendoBackingHash(float2 cell)
{
    float3 p = frac(float3(cell.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float CrescendoBackingNoise(float2 samplePosition)
{
    float2 cell = floor(samplePosition);
    float2 fraction = frac(samplePosition);
    float2 blend = fraction * fraction * (3 - 2 * fraction);
    return lerp(
        lerp(CrescendoBackingHash(cell), CrescendoBackingHash(cell + float2(1, 0)), blend.x),
        lerp(CrescendoBackingHash(cell + float2(0, 1)), CrescendoBackingHash(cell + float2(1, 1)), blend.x),
        blend.y);
}

float CrescendoRoundedBoxDistance(float2 p, float2 halfSize, float radius)
{
    radius = min(radius, min(halfSize.x, halfSize.y));
    float2 corner = abs(p) - halfSize + radius;
    return length(max(corner, 0)) + min(max(corner.x, corner.y), 0) - radius;
}

void CrescendoUiBacking_float(float2 UV, float4 Tint, float4 Card, float4 Shape, float4 Motion, float Radius, float Phase,
    float CutoutScale, out float3 Color, out float Alpha)
{
    // UI Toolkit Layout UVs cover the padded backing element independently of atlasing.
    float2 halfSize = Card.xy * 0.5;
    float2 padding = float2(Card.z, Card.w);
    float2 p = (float2(UV.x, 1 - UV.y) * 2 - 1) * (halfSize + padding);
    // The element scales around its centre. Measure the cutout in stationary panel coordinates.
    float panelDistance = CrescendoRoundedBoxDistance(p * CutoutScale, halfSize, Radius);
    Color = Tint.rgb;
    // Skip the card interior, well beyond the antialiased cutout edge.
    bool solidInk = Shape.z < 0;
    if (!solidInk && panelDistance < -max(4, Motion.w + 3))
    {
        Alpha = 0;
        return;
    }

    // Sample the moving contour once at each dot centre so the circles grow without warping.
    const float dotSpacing = 4.5;
    bool ditherInk = solidInk && Motion.w < 0;
    float2 dotCenter = (floor(p / dotSpacing) + 0.5) * dotSpacing;
    float2 samplePosition = ditherInk ? dotCenter : p;
    float2 normalized = samplePosition / max(halfSize, 1);
    float2 direction = normalize(normalized + float2(0.0001, 0.0001));
    float angle = Shape.w * 0.30;
    float2 axis = float2(cos(angle), sin(angle));
    float first = dot(direction, float2(-axis.x + axis.y, -axis.y - axis.x) * 0.70710678);
    float second = dot(direction, float2(axis.x - axis.y, axis.y + axis.x) * 0.70710678);
    float lobes = max(smoothstep(0.20, 0.98, first) * 0.90, smoothstep(0.24, 0.98, second));

    bool brushStroke = solidInk && Radius < 0;
    float time = _CrescendoUiDecorationTime * Motion.z + (brushStroke ? 0 : Phase);
    float2 noisePoint = normalized * Motion.y + float2(4.17, 9.83);
    float noise = CrescendoBackingNoise(noisePoint + time * float2(0.41, -0.28));
    float detail = CrescendoBackingNoise(noisePoint * 1.87 + time * float2(-0.29, 0.37));
    float distortion = ((noise * 0.76 + detail * 0.24) * 2 - 1) * Motion.x;

    if (solidInk)
    {
        float reach = -Shape.z;
        float lobe = (0.5 + 0.5 * cos(atan2(direction.y, direction.x) * 4 + Shape.w * 2.4));
        float expansion = 0;
        if (brushStroke)
        {
            // Preserve the original noise at the ends and reduce its amplitude along the long edges.
            float endWeight = smoothstep(0.68, 0.98, abs(normalized.x));
            distortion *= lerp(0.18, 1, endWeight);
            expansion = Phase;
        }
        float distance = CrescendoRoundedBoxDistance(samplePosition - Shape.xy, halfSize, abs(Radius))
            - reach * lobe - distortion - expansion;
        if (ditherInk)
        {
            float coverage = saturate(0.5 + distance / Motion.w);
            float radius = sqrt(coverage) * dotSpacing * 0.70710678;
            float pixelHalfWidth = 0.5 * max(length(ddx(p)), length(ddy(p)));
            float dotDistance = length(p - dotCenter);
            float ink = 1 - smoothstep(radius - pixelHalfWidth, radius + pixelHalfWidth, dotDistance);
            // Solid cells join seamlessly. Near-empty cells fade instead of flickering at subpixel sizes.
            Alpha = Tint.a * (coverage >= 1 ? 1 : ink * smoothstep(0, pixelHalfWidth, radius));
            return;
        }
        float aa = max(0.45, fwidth(distance) * 0.65) + Motion.w * 0.5;
        Alpha = Tint.a * (1 - smoothstep(-aa, aa, distance));
        return;
    }

    // Reserve horizontal clearance before warping so the outer contour stays inside its card's column.
    float softness = Motion.w;
    float reservedX = abs(Shape.x) + Motion.x * 0.75 + softness + 1;
    float growX = min(Shape.z, max(0, padding.x - reservedX));
    float2 grow = float2(growX, Shape.z) * lobes;
    float bearing = atan2(direction.y, direction.x);
    float waves = sin(3.0 * bearing + time) * 0.58 + cos(5.0 * bearing - time * 0.7) * 0.42;
    float edgeMotion = (distortion * 0.4 + waves * Motion.x * 0.6) * lerp(0.5, 1.0, lobes);
    float outer = CrescendoRoundedBoxDistance(p - Shape.xy * lobes, halfSize + grow,
        Radius + 0.26 * Shape.z * lobes) - edgeMotion;
    // Tuck the cutout under the border, independently of the outer lobes.
    // Its fade stays within the two-unit border used by the shared panel style.
    float cutout = smoothstep(-2.0, -1.0, panelDistance);
    float aa = max(0.45, fwidth(outer) * 0.65) + softness * 0.5;
    Alpha = Tint.a * (1 - smoothstep(-aa, aa, outer)) * cutout;
}

#endif
