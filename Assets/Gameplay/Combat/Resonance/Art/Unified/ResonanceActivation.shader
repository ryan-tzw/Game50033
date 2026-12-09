Shader "Game50033/Resonance/Procedural Activation"
{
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

            CBUFFER_START(UnityPerMaterial)
            float4 _Tint, _Hot, _SourceTint;
            float4 _Origin, _Forward, _TimeAndMode, _Dimensions;
            float4 _Footprint, _Stretch, _FieldCentre, _SustainTiming, _Identity;
            float4 _RevisedContact;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 uv : TEXCOORD1;
                float4 color : COLOR;
            };
            Varyings Vert(float3 position : POSITION, float4 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings result;
                result.world = TransformObjectToWorld(position);
                result.positionCS = TransformWorldToHClip(result.world);
                result.uv = uv;
                result.color = color;
                return result;
            }

            float Ease(float p) { return 1.0 - pow(1.0 - saturate(p), 3.0); }
            float Band(float x, float width)
            {
                float edge = max(.001, width);
                return 1.0 - smoothstep(edge * .55, edge, abs(x));
            }
            float GlowBand(float x, float width)
            {
                float u = x / max(width, .0001);
                return exp(-u * u);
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

            float3 Trail(float2 p, float2 d, float size, float width, float clock)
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
                return _Tint.rgb * trail * .85 + _Hot.rgb * exp(-length(p) / max(.016, width * .12)) * 1.2;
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

            float Hash(float2 p)
            {
                float3 h = frac(p.xyx * .1031);
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3. - 2. * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1., 0.)), f.x),
                    lerp(Hash(i + float2(0., 1.)), Hash(i + 1.), f.x), f.y);
            }

            float2 Unstretch(float2 p)
            {
                return p - _Stretch.xy * dot(p, _Stretch.xy) * (1. - 1. / max(1., _Stretch.z));
            }

            float Boundary(float2 p, float2 forward)
            {
                p = Unstretch(p);
                float outer = _Footprint.z, inner = _Footprint.y;
                if (_Footprint.x > 2.5)
                    return length(p - forward * clamp(dot(p, forward), -_Footprint.w, _Footprint.w)) - outer;
                float r = length(p);
                if (_Footprint.x < 1.5) return r - outer;

                float halfAngle = radians(_Stretch.w * .5);
                if (halfAngle >= PI - .000001)
                    return inner > 0. ? max(r - outer, inner - r) : r - outer;
                float2 q = float2(abs(Cross(forward, p)), dot(forward, p));
                float2 side = float2(sin(halfAngle), cos(halfAngle));
                bool insideAngle = q.y >= r * side.y;
                float distance = insideAngle ? abs(r - outer) : length(q - side * outer);
                if (inner > 0.)
                    distance = min(distance, insideAngle ? abs(r - inner) : length(q - side * inner));
                distance = min(distance, length(q - side * clamp(dot(q, side), inner, outer)));
                return insideAngle && r >= inner && r <= outer ? -distance : distance;
            }

            float3 Burst(float2 ground, float2 p, float2 forward, float size, float age, float duration)
            {
                float q = Ease(age / .30);
                float live = 1. - smoothstep(.10, duration, age);
                float2 centre = _FieldCentre.xz - _Origin.xz;
                float r = length(ground - centre) / size;
                float angle = atan2(ground.y - centre.y, ground.x - centre.x);
                float front = .30 + q * 1.20;
                float edge = Boundary(centre + (ground - centre) / front, forward) * front / size;
                edge -= (.05 + .075 * q) * sin(angle * 9. + 1.6 * sin(angle * 4.) - age * 13.);
                float wave = GlowBand(edge, .11 + q * .10) * live;
                float wake = GlowBand(r - front * .76, .27) * live * (.35 + .65 * Noise(ground / size * 6. - age * 3.));
                float coreRadius = max(.06, .38 * (1. - Ease(age / .25)));
                float2 cp = p / size;
                float core = exp(-pow(length(cp - View(float3(0., .10, 0.))) / coreRadius, 2.)) * exp(-age * 18.);
                float body = GlowBand(length(cp - View(float3(0., .12 + q * .35, 0.))), .40 + q * .24) * exp(-age * 8.);
                float recoil = age - .19;
                float returning = recoil > 0. ? GlowBand(r - (.96 - Ease(recoil / .35) * .65), .10) * exp(-recoil * 7.)
                    * (.45 + .55 * Noise(ground / size * 8. + age)) : 0.;
                float residue = GlowBand(r - (.52 + q * .39), .22) * exp(-age / (duration * .44))
                    * Noise(ground * 5. + float2(age * 2.4, -age * 1.1));
                float3 ink = lerp(_Tint.rgb, float3(1., .83, .53), .24);
                float3 hot = lerp(_Tint.rgb, float3(1., .88, .65), .76);
                return (ink * (wave * 1.2 + wake * .75 + body * 2.5 + returning * .45 + residue * .55)
                    + hot * (core * 4.5 + GlowBand(edge, .032) * live * 1.65)) * 1.25;
            }

            float3 Beacon(float2 p, float age, float size)
            {
                float collapse = smoothstep(.012, _Identity.x, age);
                float height = _Identity.y * Ease((age - .043) / .145);
                float2 axis = Unit(View(float3(0., 1., 0.)));
                float2 local = float2(dot(p, float2(axis.y, -axis.x)), dot(p, axis)) / size;
                float top = max(.001, length(View(float3(0., height, 0.))));
                float y = local.y / top;
                float body = smoothstep(0., .075, local.y) * (1. - smoothstep(.88, 1.02, y));
                float width = lerp(.105, .027, collapse) * (1. - .35 * saturate(y));
                float live = smoothstep(.025, .075, age) * (1. - smoothstep(.19, .31, age));
                float streak = .70 + .30 * Noise(float2(local.x * 24., local.y * 9. - age * 36.));
                float3 ink = live * body * (_Tint.rgb * (Band(local.x, width) * .95 + Band(local.x, width * 2.5) * .20)
                    * streak + _Hot.rgb * Band(local.x, width * .38) * 1.05);

                float spiralLive = smoothstep(.012, .043, age) * (1. - smoothstep(.13, .245, age));
                if (spiralLive > .001)
                {
                    float shell = 0., filament = 0.;
                    float baseRadius = lerp(.68, .045, collapse);
                    [loop] for (int strand = 0; strand < 3; ++strand)
                    {
                        float angle = strand * 2.094395 + collapse * 4.2;
                        float2 previous = View(float3(cos(angle), 0., sin(angle)) * baseRadius);
                        [loop] for (int j = 1; j <= 12; j++)
                        {
                            float z = j / 12.;
                            float th = angle + z * 5.4;
                            float r = baseRadius * pow(1. - z, 1.35) + .012;
                            float2 next = View(float3(cos(th) * r, height * z, sin(th) * r));
                            float d = Segment(p / size, previous, next);
                            float w = (.043 - .022 * z) * lerp(1., .55, collapse);
                            float taper = 1. - smoothstep(.80, 1., z);
                            shell = max(shell, Band(d, w * 1.5) * taper);
                            filament = max(filament, Band(d, w * .46) * taper);
                            previous = next;
                        }
                    }
                    ink += spiralLive * (_Tint.rgb * shell * .75 + lerp(_Tint.rgb, _Hot.rgb, .52) * filament * .65);
                }
                return ink;
            }

            float FaultLines(float2 q, float t, float sheet)
            {
                float2 z = q * 2.4 + float2(sheet * .21, -sheet * .39);
                float2 bend = float2(Noise(z * .68 + t * .19), Noise(z * .68 + float2(8., 4.) - t * .16)) - .5;
                float f = Noise(z + bend * 2.9 + float2(t * .37, -t * .28));
                float ridge = (f - .51) / .085;
                float branch = (Noise(z * 1.51 - bend * 2. + float2(5., t * .31)) - .46) / .064;
                return .08 + .92 * max(exp(-ridge * ridge), exp(-branch * branch) * .59);
            }

            float4 Standing(float2 p, float2 forward, float age, float duration, float tickAge)
            {
                float radius = max(.05, _Footprint.z);
                float reach = _Dimensions.x;
                float fade = 1. - smoothstep(_Identity.z, duration, age);
                float edge = Boundary(p, forward);
                float phase = 1. - saturate(-edge / radius);
                float conversion = smoothstep(0., _SustainTiming.x, age);
                float front = lerp(1.08, -.08, conversion);
                float cover = smoothstep(front - .06, front + .06, phase);
                float tick = age < _Identity.z ? smoothstep(0., .040, tickAge)
                    * (1. - smoothstep(.080, _SustainTiming.w, tickAge)) : 0.;
                float pulseAge = saturate(tickAge / _SustainTiming.y);
                float travel = Ease(pulseAge) * _SustainTiming.z * reach;
                float width = reach * lerp(.035, .068, pulseAge);
                float pulseFront = GlowBand(edge - travel, width);
                float wake = GlowBand(edge - max(0., travel - reach * .11), width * 1.8);
                float window = age < _Identity.z ? smoothstep(0., .028, tickAge)
                    * (1. - smoothstep(_SustainTiming.y * .83, _SustainTiming.y * 1.28, tickAge)) : 0.;
                float outside = smoothstep(-reach * .025, reach * .025, edge);
                float pulse = window * outside * (1. - .45 * pulseAge);

                float outline = (GlowBand(edge, radius * .030) + GlowBand(edge, radius * .09) * .58) * cover;
                float body = (1. - smoothstep(-radius * .09, 0., edge)) * cover;
                float3 gold = _Tint.rgb;
                float3 hot = lerp(gold, float3(1., .90, .62), .62);
                float alpha = 0.;
                float3 ink = 0.;
                if (body > .001)
                {
                    float2 loc = Unstretch(p);
                    [unroll] for (int sheet = 0; sheet < 3; ++sheet)
                    {
                        float layer = sheet;
                        float2 world = loc + float2(0., -.6 * (layer + .5) / 3.);
                        float clock = 1.9 + age * .42;
                        float angle = layer * 1.73 + .4;
                        float2 q = world * .8 + float2(17.17,31.13) * layer
                            + float2(cos(angle), sin(angle)) * clock * (.85 + .07 * layer);
                        float2 warp = float2(Noise(q * .63 + clock * float2(.11,-.08)),
                            Noise(q * .63 + float2(9.2,14.7) - clock * float2(.06,.09)));
                        float field = Noise(q + (warp - .5) * 2.532);
                        float currents = smoothstep(.51, .93875, 1. - abs(field * 2. - 1.));
                        float harmonic = FaultLines(loc, age, layer);
                        float energy = (.04 + 1.36 * harmonic) * (.55 + .45 * currents);
                        float opacity = body * (.10 + energy * .20);
                        float paint = (.28 + (.16 + .84 * harmonic) * .85) * (6.19 * .73) * (1. + tick * 1.25);
                        float3 amber = lerp(gold * float3(1., .35, .19), gold, harmonic);
                        float3 current = amber * (paint * (.25 + .75 * harmonic)) + hot * tick * (.20 + .70 * harmonic);
                        float3 ridges = lerp(gold, hot, .45) * harmonic * harmonic * (.37 + tick * .72) * body;
                        ink = ink * (1. - opacity) + current * opacity + ridges;
                        alpha += (1. - alpha) * opacity;
                    }
                }
                float rimCore = GlowBand(edge, radius * .016) * cover;
                ink += lerp(gold, hot, .44) * outline * (.28 + .86 * tick) + hot * rimCore * (.26 + tick * .56);
                ink += (gold * (pulseFront * .86 + wake * .20) + hot * pulseFront * pulseFront * .68) * pulse;

                float vortexLife = smoothstep(.012, .05, age) * (1. - smoothstep(.28, .48, age));
                float vortex = GlowBand(phase - front, .085) * (1. - smoothstep(-.035, 0., edge)) * vortexLife;
                float polar = atan2(p.y, p.x);
                float swirl = GlowBand(sin(polar * 2. + (phase - front) * 8. - conversion * 7.6), .34);
                ink += (_SourceTint.rgb * swirl * .29 + lerp(_SourceTint.rgb, float3(1., .91, .68), .62)
                    * (.72 + .48 * vortex)) * vortex;
                return float4(ink * 1.25, alpha) * fade;
            }

            float3 Ignition(float2 p, float2 forward, float progress)
            {
                float2 local = float2(dot(p, forward), dot(p, Side(forward)) * 1.45);
                float radius = length(local);
                float fade = smoothstep(0., .10, progress) * (1. - smoothstep(.20, 1., progress));
                float core = Band(radius, lerp(.27, .53, Ease(progress)));
                float halo = Band(radius, lerp(.48, .90, Ease(progress)));
                return (_Hot.rgb * core * 1.1 + _Tint.rgb * halo * .72) * fade;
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
                float size = max(.02, _Dimensions.x), width = max(.02, _Dimensions.y);
                float3 rgb = 0.;
                switch ((int)_TimeAndMode.z)
                {
                    case 0: rgb = Trail(p, f, size, width, age); break;
                    case 1: rgb = Contact(p / size, f, e); break;
                    case 3: rgb = Burst(ground, View(input.world - _FieldCentre.xyz), forward, size, age, duration); break;
                    case 4:
                    {
                        float4 wave = Standing(ground, forward, age, duration, _Dimensions.w);
                        return half4(wave.rgb * _Dimensions.z, wave.a);
                    }
                    case 11: rgb = Ignition(p / size, f, e); break;
                    case 9: rgb = Beacon(p, age, size); break;
                    case 10:
                    {
                        float2 uv = input.uv.xy * 2. - 1.;
                        float shape = input.uv.z;
                        float r = shape < .5 ? length(uv) : abs(uv.x);
                        float3 tint = input.color.rgb;
                        float halo = GlowBand(r, .65);
                        float core = GlowBand(r, .25);
                        if (shape < .5)
                            rgb = tint * (halo * .88 + core * 1.30);
                        else if (shape < 1.5)
                            rgb = tint * (halo * 1.12 + core * 2.30) + lerp(tint, float3(1., .88, .65), .62) * GlowBand(r, .18) * 2.55;
                        else if (shape < 2.5)
                            rgb = tint * GlowBand(r, .48) * lerp(.35, 1.6, input.uv.y);
                        else
                        {
                            float segment = input.uv.w;
                            float along = input.uv.y * (segment + 2.) - 1.;
                            float distance = length(float2(uv.x, along - clamp(along, 0., segment)));
                            float edge = 1. - smoothstep(.79, 1., distance);
                            rgb = (tint * GlowBand(distance, .65) * .85
                                + lerp(tint, _Hot.rgb, .27) * GlowBand(distance, .38) * 2.4)
                                * edge * lerp(.55, 1., input.uv.y);
                        }
                        rgb *= input.color.a * _Identity.w;
                        break;
                    }
                }
                return half4(rgb * _Dimensions.z, 0.);
            }
            ENDHLSL
        }
    }
}
