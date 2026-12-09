Shader "Game50033/Resonance/Procedural Activation"
{
    Properties
    {
        [NoScaleOffset] _EchoSprite("Replay sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_EchoSprite);
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint, _Hot, _SourceTint;
            float4 _Origin, _Forward, _TimeAndMode, _Dimensions, _Left, _Right;
            float4 _Footprint, _Stretch;
            float4 _GhostOne, _GhostTwo, _GhostThree, _EchoOffset, _EchoSize, _EchoUV;
            float4 _RevisedContact, _Ribbons, _Energy, _DischargeDetail;
            float _FragmentLifetime;
            float _Projectile;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings result;
                result.world = TransformObjectToWorld(position);
                result.positionCS = TransformWorldToHClip(result.world);
                return result;
            }

            float Hash(float n) { return frac(sin(n * 127.1 + 311.7) * 43758.5453); }
            float Ease(float p) { return 1.0 - pow(1.0 - saturate(p), 3.0); }
            float Band(float x, float width)
            {
                float edge = max(.001, width);
                return 1.0 - smoothstep(edge * .55, edge, abs(x));
            }
            float Segment(float2 p, float2 a, float2 b)
            {
                float2 d = b - a;
                return length(p - a - d * saturate(dot(p - a, d) / max(dot(d,d), 1e-6)));
            }
            float Cross(float2 a, float2 b) { return a.x * b.y - a.y * b.x; }
            float2 Unit(float2 p) { return dot(p,p) > 1e-7 ? normalize(p) : float2(1,0); }
            float2 Side(float2 p) { return float2(-p.y, p.x); }
            float2 View(float3 offset) { return mul((float3x3)UNITY_MATRIX_V, offset).xy; }
            float Envelope(float t) { return smoothstep(0.0, .08, t) * (1.0 - smoothstep(.34, 1.0, t)); }

            float3 Trail(float2 p, float2 d, float size, float width, float clock, float transfer)
            {
                float along = -dot(p, d) / size;
                float across = dot(p, Side(d)) / width;
                float env = smoothstep(0., .13, along) * (1. - smoothstep(.55, 1., along));
                float trail = 0.;
                [unroll] for(int i = 0; i < 4; ++i)
                {
                    float f = i;
                    float wave = sin(along * 9.36 - clock * 53. + f * 1.65) * .14 * (.45 + along * 1.17)
                        * lerp(1., _RevisedContact.z, _RevisedContact.w);
                    float lane = (f - 1.5) * .11 * (.3 + along * .78);
                    trail += Band(across - wave - lane, .10 * (1. - .65 * saturate(along))
                        * lerp(1., _RevisedContact.y, _RevisedContact.w)) * env;
                }
                return _Tint.rgb * trail * .85 + _Hot.rgb * exp(-length(p) / max(.016, width * .12)) * (1.2 - transfer * .25);
            }

            float3 Contact(float2 p, float2 d, float t)
            {
                float angle = atan2(p.y, p.x) - atan2(d.y, d.x);
                float radius = length(p);
                float live = 1. - smoothstep(.24, 1., t);
                float spark = pow(abs(cos(angle * 3.)), 12.) * Band(radius - .03, .10 * (1. - t * .65));
                if (_RevisedContact.w > 0.)
                {
                    float front = Band(radius - (.035 + Ease(t) * .32), .036);
                    float corona = exp(-radius * 9.) * (.65 + .35 * cos(angle * 5. + radius * 29. + t * 8.));
                    float white = exp(-radius * 24.) * (1. - smoothstep(.04, .55, t));
                    return (_Tint.rgb * (corona * 1.1 + front * .55)
                        + _Hot.rgb * (white * 2.3 + spark * .85)) * live * _RevisedContact.x;
                }
                return (_Hot.rgb * (spark * 1.8 + exp(-radius * 40.))
                    + _Tint.rgb * Band(radius - .02 - t * .11, .018)) * live;
            }

            float3 Eruption(float2 p, float2 forward, float phase)
            {
                float rise = Ease(saturate(phase * 1.45));
                float life = smoothstep(0., .085, phase) * (1. - smoothstep(.44, 1., phase));
                float peak = max(_Tint.r, max(_Tint.g, _Tint.b));
                float3 tint = max(0., lerp(peak.xxx, _Tint.rgb, _DischargeDetail.x));
                float3 hot = lerp(tint, _Hot.rgb, _DischargeDetail.y);
                float body = 0., cores = 0., fragments = 0.;
                [loop] for (int i = 0; i < min(14, (int)_Ribbons.x); ++i)
                {
                    float seed = Hash(i + 1.);
                    float angle = i * 2.39996 + phase * (.3 + seed * .55);
                    float2 radial = float2(cos(angle), sin(angle));
                    float2 side = Side(radial);
                    float2 start = radial * (.045 + seed * .14) * _Energy.x;
                    float2 prev = View(float3(start.x, .015, start.y));
                    float distance = 2., inner = 2.;
                    [unroll] for (int j = 1; j <= 6; ++j)
                    {
                        float z = j / 6.;
                        float2 curl = side * sin(z * (3.4 + seed) + phase * 4. - seed * 6.)
                            * _Ribbons.z * z;
                        float2 ribbonPoint = start + (radial * (z * z * (.37 + seed * .32))
                            + curl + forward * (.12 * z)) * _Energy.x * rise;
                        float height = (z * (.47 + seed * .52) + .13 * sin(z * 3.)) * _Ribbons.w * rise;
                        float2 next = View(float3(ribbonPoint.x, height, ribbonPoint.y));
                        float width = _Ribbons.y * (.76 + seed * .48) * (1.15 - .78 * z)
                            * (1. - smoothstep(.50, 1., phase) * .70);
                        width *= .77 + .23 * sin(z * 18. - phase * 16. + seed * 27.);
                        float segmentDistance = Segment(p, prev, next) / max(.009, width);
                        float erosion = smoothstep(.47, 1., phase) * (.35 + .65 * z);
                        float breakSeed = Hash(i * 13. + j);
                        float breakup = smoothstep(breakSeed, breakSeed + .22, erosion);
                        distance = min(distance, segmentDistance + breakup * 1.3);
                        inner = min(inner, segmentDistance + .32 * z + breakup);
                        prev = next;
                    }
                    body += (1. - smoothstep(.45, 1.1, distance)) * (.65 + seed * .35);
                    cores += 1. - smoothstep(.09, .50, inner);
                    if (Hash(i + 73.) < _DischargeDetail.w)
                    {
                        float age = max(0., phase - .30);
                        float2 drift = radial * (.32 + seed * .33 + age * .51) * _Energy.x;
                        float height = (.31 + seed * .48 + age * .60) * _Ribbons.w;
                        float2 mote = View(float3(drift.x, height, drift.y));
                        fragments += Band(Segment(p, mote, mote - View(float3(radial.x, 1.25, radial.y)) * .07),
                            .014 + seed * .012);
                    }
                }
                // Project a ground-plane burst independently of the upright ribbons.
                float2 x = View(float3(1, 0, 0)), zAxis = View(float3(0, 0, 1));
                float det = Cross(x, zAxis);
                float2 ground = float2(Cross(p, zAxis), Cross(x, p)) / (abs(det) > .01 ? det : -.01);
                float angleGround = atan2(ground.y, ground.x);
                float r = length(ground) / max(.18, _Energy.x);
                float rip = r - (.12 + rise * .74) * (.91 + .09 * cos(angleGround * 9. + phase * 9.));
                float groundLight = (Band(rip, .09) + exp(-r * 6.) * (1.35 - phase))
                    * _DischargeDetail.z * (1. - smoothstep(.28, .85, phase));
                float fragmentAge = saturate((phase - .30) / (.70 * _FragmentLifetime));
                float fragmentLife = smoothstep(0., .18, fragmentAge) * (1. - smoothstep(.4, 1., fragmentAge));
                return (tint * (1. - exp(-body * _Energy.y)) * life
                    + hot * (saturate(cores * .72) * life * _Energy.w + fragments * fragmentLife * .65)
                    + lerp(tint, hot, .38) * groundLight * life) * _Energy.z;
            }

            float3 ReleaseRibbons(float2 p, float2 forward, float e, int kind)
            {
                if (length(p) > 1.48) return 0.;
                float spread = Ease(e);
                float ribbons = 0., sparks = 0.;
                bool directional = kind == 0;
                bool outward = kind == 1;
                bool converge = kind == 3;
                float strength = directional ? .85 : outward ? 1. : converge ? .9 : kind == 4 ? .42 : .68;
                [loop] for (int i = 0; i < 9; ++i)
                {
                    float ang = i * 2.39996;
                    float2 d = float2(cos(ang), sin(ang));
                    float seed = Hash(i + 1.);
                    float len = .22 + .32 * seed;
                    float2 first = d * (converge ? .43 * (1. - spread) + .03 : .06);
                    float2 prev = View(float3(first.x, 0., first.y));
                    [loop] for (int j = 1; j <= 8; ++j)
                    {
                        float z = j * .125;
                        float2 v = d * (.06 + spread * .48 * z);
                        float h = e * len * z + .24 * sin(z * 1.5) * sin(e * PI);
                        if (directional)
                        {
                            v = d * (.06 + spread * .16 * z) + forward * spread * .58 * z;
                            h *= .48;
                        }
                        else if (converge)
                        {
                            v = d * (.43 * (1. - spread) * (1. - z) + .025) + forward * .13 * z;
                            h *= .70;
                        }
                        else if (!outward)
                        {
                            v = d * (.04 + spread * .20 * z);
                            h *= kind == 4 ? .36 : .56;
                        }
                        float2 next = View(float3(v.x, h, v.y)) + float2(.035 * sin(z * 5. + ang) * z, 0.);
                        ribbons += Band(Segment(p, prev, next), .018 * (1. - .65 * z)) * (1. - z * .45);
                        prev = next;
                    }
                    float2 fragment = d * (.1 + spread * (.4 + .34 * seed));
                    float height = sin(e * PI) * (.14 + .22 * seed);
                    if (directional) { fragment = (forward * .55 + d * .18) * spread; height *= .55; }
                    if (converge) { fragment = d * .47 * (1. - spread); height *= .8; }
                    if (!directional && !converge && !outward) { fragment *= .6; height *= .6; }
                    sparks += Band(length(p - View(float3(fragment.x, height, fragment.y))), .012);
                }
                float core = exp(-length(p - float2(0., .035)) * 15.) * (1. - smoothstep(.08, .38, e));
                return (_Tint.rgb * ribbons * .23 + _Hot.rgb * (sparks * .85 + core * 1.4))
                    * Envelope(e) * strength;
            }

            float3 Burst(float2 p, float age, float duration)
            {
                float r = length(p);
                float a = atan2(p.y, p.x);
                float e = saturate(age / (duration * .56));
                float front = lerp(.09, 1., Ease(e));
                float perturb = .89 + .11 * cos(a * 12. + .24 * sin(a * 7.));
                float edge = r - front * perturb + .012 * sin(a * 17. + e * 4.) * (1. - e);
                float shards = 0.;
                [loop] for (int i = 0; i < 24; ++i)
                {
                    float seed = Hash(i + 3.);
                    float ang = i * 2.39996;
                    float2 d = float2(cos(ang), sin(ang));
                    float start = front * (.68 + .22 * seed);
                    float finish = min(1., start + .12 + .17 * Hash(i + 4.));
                    shards += Band(Segment(p, d * start, d * finish), .009 + .008 * seed);
                }
                float footprint = 1. - smoothstep(.985, 1.015, r);
                return (_Tint.rgb * (Band(edge, .041) * 1.3 + (1. - smoothstep(front - .04, front, r)) * .10)
                    + _Hot.rgb * (Band(edge, .014) * .95 + shards * .85)) * Envelope(age / duration) * footprint;
            }

            float Boundary(float2 p, float2 forward)
            {
                if (_Footprint.x > 2.5)
                {
                    float halfLength = _Footprint.w;
                    return length(p - forward * clamp(dot(p, forward), -halfLength, halfLength)) - _Footprint.z;
                }
                float2 axis = dot(_Stretch.xy, _Stretch.xy) > 1e-6 ? Unit(_Stretch.xy) : float2(0,1);
                p -= axis * dot(p, axis) * (1. - 1. / _Stretch.z);
                float r = length(p);
                float edge = r - _Footprint.z;
                if (_Footprint.x > 1.5)
                {
                    edge = max(edge, _Footprint.y - r);
                    if (_Stretch.w < 359.99)
                    {
                        float a = abs(atan2(Cross(forward, p), dot(forward, p)));
                        edge = max(edge, sin(clamp(a - radians(_Stretch.w * .5), -HALF_PI, HALF_PI)) * r);
                    }
                }
                return edge;
            }

            float4 Standing(float2 p, float2 forward, float age, float duration, float tickAge)
            {
                float size = max(.1, _Dimensions.x);
                float2 local = float2(dot(p, Side(forward)), dot(p, forward)) / size;
                float life = smoothstep(0., .07, age) * (1. - smoothstep(max(.08, duration - .14), duration, age));
                float tick = exp(-tickAge * 19.);
                float ignition = exp(-age * 13.);
                float edge = Boundary(p, forward) / size;
                float lane = round(local.y / .17);
                float wave = sin(local.x * 19. + age * 7. + lane * .7) * (.025 + .018 * tick);
                float lines = Band(local.y - lane * .17 - wave, .015) * step(abs(lane), 5.);
                float outline = Band(edge, .023);
                float pulse = Band(edge + .6 * (1. - Ease(tickAge / .22)), .017) * tick;
                float start = Band(edge + .38, .026) * ignition;
                float3 color = _Tint.rgb * (.11 + .12 * tick + lines * (.36 + .43 * tick) + outline * .65)
                    + _Hot.rgb * (pulse * .65 + start * .5);
                return float4(color * life, (.14 + lines * .10 + outline * .18) * life);
            }

            float3 Crosswind(float2 p, float2 forward, float time)
            {
                float x = -dot(p, forward), y = dot(p, Side(forward));
                if (x < .025 || x > min(.75, time * 2.5 + .1) || abs(y) > .38) return 0.;
                float cuts = 0.;
                [loop] for (int i = 0; i < 14; ++i)
                {
                    float lane = Hash(i + 17.) - .5;
                    float start = .03 + frac(Hash(i + 9.) + time * 3.) * .57;
                    float u = (x - start) / (.16 + Hash(i + 42.) * .23);
                    float across = lane * (.33 + (x - start) * 1.8);
                    float width = (.010 + Hash(i + 67.) * .014) * (.15 + .85 * saturate(u * 5.)) * (1. - .65 * saturate(u));
                    cuts = max(cuts, step(0., u) * step(u, 1.) * Band(y - across, width) * step(.04, abs(y)));
                }
                return (_Tint.rgb * .85 + _Hot.rgb * .60) * cuts * smoothstep(0., .035, time);
            }

            float2 TriangleEdge(float t, float2 l, float2 r, out float2 outward)
            {
                float i = floor(t * 3.);
                float u = frac(t * 3.);
                float2 a = i == 0. ? 0. : (i == 1. ? l : r);
                float2 b = i == 0. ? l : (i == 1. ? r : 0.);
                float2 position = lerp(a, b, u);
                outward = Unit(position - (l + r) / 3.);
                return position;
            }

            float3 Shred(float2 p, float size, float age, float duration, bool isTriangle)
            {
                float t = age / duration;
                p /= size;
                float2 l = _Left.xz / size, r = _Right.xz / size;
                float shards = 0.;
                [loop] for (int i = 0; i < 22; ++i)
                {
                    float angle = i * (TWO_PI / 22.) + Hash(i + 8.) * .12;
                    float2 outward = float2(cos(angle), sin(angle));
                    float2 edge = outward;
                    if (isTriangle) edge = TriangleEdge(i / 22., l, r, outward);
                    float start = lerp(.25, 1.02, Ease(age / (duration * .39))) * (.68 + .30 * Hash(i + 13.));
                    float2 a = edge * start + outward * age * .3;
                    float2 b = a + outward * (.18 + .20 * Hash(i + 3.));
                    shards = max(shards, Band(Segment(p, a, b), .018 + .018 * Hash(i + 4.)));
                }
                return lerp(_Tint.rgb, _Hot.rgb, .44) * shards * Envelope(t);
            }

            float AreaOutline(float2 p, float size, bool isTriangle)
            {
                if (!isTriangle) return abs(length(p) - size);
                return min(Segment(p, 0., _Left.xz), min(Segment(p, _Left.xz, _Right.xz), Segment(p, _Right.xz, 0.)));
            }

            float ProjectileSilhouette(float3 world, float3 centre)
            {
                if (_EchoSize.x <= 0.) return 0.;
                float2 p = View(world - centre - _EchoOffset.xyz);
                if (_EchoSize.y <= 0.)
                    return Band(Segment(p, View(_Left.xyz), View(_Right.xyz)), _EchoSize.x * .5);
                if (_EchoUV.z <= 0.)
                    return 1. - smoothstep(.43, .50, length(p / _EchoSize.xy));
                float2 uv = p / _EchoSize.xy * _EchoSize.zw + .5;
                if (any(uv < 0.) || any(uv > 1.)) return 0.;
                return SAMPLE_TEXTURE2D(_EchoSprite, sampler_PointClamp, _EchoUV.xy + uv * _EchoUV.zw).a;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 delta = input.world - _Origin.xyz;
                float2 ground = delta.xz;
                float2 p = View(delta);
                float2 f = Unit(View(_Forward.xyz));
                float2 forward = Unit(_Forward.xz);
                float age = _TimeAndMode.x, duration = max(.001, _TimeAndMode.y);
                float e = saturate(age / duration);
                int kind = (int)_TimeAndMode.w;
                float size = max(.02, _Dimensions.x), width = max(.02, _Dimensions.y);
                float3 rgb = 0.;
                switch ((int)_TimeAndMode.z)
                {
                    case 0: rgb = Trail(p, f, size, width, age, _TimeAndMode.w); break;
                    case 1: rgb = Contact(p / size, f, e); break;
                    case 2: rgb = _RevisedContact.w > 0. ? Eruption(p / size, forward, e)
                        : ReleaseRibbons(p / size, forward, e, kind); break;
                    case 3: rgb = Burst(ground / size, age, duration); break;
                    case 4:
                    {
                        float4 wave = Standing(ground, forward, age, duration, _Dimensions.w);
                        return half4(wave.rgb * _Dimensions.z, wave.a);
                    }
                    case 5: rgb = Crosswind(float2(p.x, p.y * size / width) / size * .75, f, age); break;
                    case 6: rgb = Shred(ground, size, age, duration, kind == 1); break;
                    case 7:
                    {
                        if (_Projectile > .5)
                        {
                            float echo = ProjectileSilhouette(input.world, _Origin.xyz) * .52
                                + ProjectileSilhouette(input.world, _GhostOne.xyz) * .24
                                + ProjectileSilhouette(input.world, _GhostTwo.xyz) * .14
                                + ProjectileSilhouette(input.world, _GhostThree.xyz) * .08;
                            float reconstruct = kind == 3 ? lerp(.32, 1., smoothstep(0., .12, age)) : 1.;
                            rgb = lerp(_Tint.rgb, _Hot.rgb, .35) * echo * smoothstep(0., .026, age) * reconstruct;
                        }
                        else
                        {
                            float widthWorld = max(.015, size * .025);
                            float d = AreaOutline(ground, size, (kind & 1) != 0);
                            float reveal = 1.;
                            if (kind >= 2)
                                reveal = smoothstep(.0, .20, e + .15 - saturate(dot(ground, forward) / size) * .14);
                            float echo = Band(d, widthWorld) + Band(AreaOutline(ground + forward * widthWorld * 2.,
                                size, (kind & 1) != 0), widthWorld) * .22;
                            rgb = (_Tint.rgb * echo + _Hot.rgb * Band(d, widthWorld * .48)) * Envelope(e) * reveal;
                        }
                        break;
                    }
                    case 8:
                    {
                        float beamEnd = length(View(_Forward.xyz * size));
                        float2 end = f * beamEnd;
                        float distanceToBeam = Segment(p, 0., end);
                        float reveal = smoothstep(-.1, .12, e * 4. - dot(p, f) / max(.01, beamEnd));
                        float3 ink = lerp(_SourceTint.rgb, _Tint.rgb, smoothstep(.01, .30, e));
                        rgb = (ink * Band(distanceToBeam, width * .5)
                            + _Hot.rgb * Band(distanceToBeam, width * .17)) * Envelope(e) * reveal;
                        break;
                    }
                }
                return half4(rgb * _Dimensions.z, 0.);
            }
            ENDHLSL
        }
    }
}
