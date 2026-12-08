#ifndef CRESCENDO_FIRE_SWEEP_INCLUDED
#define CRESCENDO_FIRE_SWEEP_INCLUDED

float FireSweepLag(float angle, float heading, float pitch)
{
    float turns = (heading - angle) / pitch;
    return frac(turns) * pitch;
}

float FireSweepLaneDistance(float radius, float lag, float pitch)
{
    return radius * sin(min(PI * .5, min(lag, pitch - lag)));
}

// Positive distances are inside the jet or the union of recently swept lanes.
// The same arrival and angular tolerance determine gameplay coverage.
float3 EvaluateFireSweep(float radius, float angle, float4 shape, float4 timing, float4 trail, out float nearest)
{
    float localTime = timing.x - radius / shape.w;
    float latest = clamp(localTime, 0.0, timing.w);
    float lag = FireSweepLag(angle, timing.y + latest * timing.z, shape.z);
    nearest = FireSweepLaneDistance(radius, lag, shape.z);
    float jet = min(min(shape.x - radius, shape.y - nearest),
        min(localTime, timing.w - localTime) * shape.w);

    float tolerance = asin(saturate(shape.y / max(.0001, radius)));
    bool insideLatest = radius <= shape.y || min(lag, shape.z - lag) <= tolerance;
    float arrival = insideLatest ? latest : latest - (lag - tolerance) / timing.z;
    float age = localTime - arrival;

    float first = max(0.0, localTime - trail.x);
    float span = max(0.0, latest - first) * timing.z;
    float trailLag = lag <= span ? 0.0 : min(lag - span, shape.z - lag);
    float sweptDistance = radius * sin(min(PI * .5, trailLag));
    float coverage = min(min(shape.x - radius, shape.y - sweptDistance),
        min(localTime, timing.w + trail.x - localTime) * shape.w);
    if (first > latest || localTime < 0.0) coverage = -1.0;
    if (arrival < 0.0 || localTime < 0.0 || radius > shape.x) age = 1e5;
    return float3(jet, coverage, age);
}

float3 EvaluateFireSweep(float radius, float angle, float4 shape, float4 timing, float4 trail)
{
    float nearest;
    return EvaluateFireSweep(radius, angle, shape, timing, trail, nearest);
}

#endif
