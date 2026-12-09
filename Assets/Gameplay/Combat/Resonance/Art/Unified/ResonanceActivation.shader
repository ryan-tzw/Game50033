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
            float4 _Tint, _Hot;
            float4 _Origin, _Forward, _TimeAndMode, _Dimensions;
            float4 _Footprint, _Stretch, _FieldCentre, _SustainTiming, _Identity;
            float4 _RevisedContact;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 color : COLOR;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, float4 color : COLOR)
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
                float wave = Band(edge, .11 + q * .10) * live;
                float wake = Band(r - front * .76, .27) * live * (.35 + .65 * Noise(ground / size * 6. - age * 3.));
                float coreRadius = max(.06, .38 * (1. - Ease(age / .25)));
                float2 cp = p / size;
                float core = exp(-pow(length(cp - View(float3(0., .10, 0.))) / coreRadius, 2.)) * exp(-age * 18.);
                float body = Band(length(cp - View(float3(0., .12 + q * .35, 0.))), .40 + q * .24) * exp(-age * 8.);
                float recoil = age - .19;
                float returning = recoil > 0. ? Band(r - (.96 - Ease(recoil / .35) * .65), .10) * exp(-recoil * 7.)
                    * (.45 + .55 * Noise(ground / size * 8. + age)) : 0.;
                return _Tint.rgb * (wave * 1.2 + wake * .75 + body * 1.9 + returning * .45)
                    + _Hot.rgb * (core * 3.8 + Band(edge, .032) * live * .9);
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
                float fade = 1. - smoothstep(_Identity.z, duration, age);
                float edge = Boundary(p, forward);
                float phase = 1. - saturate(-edge / radius);
                float conversion = smoothstep(0., _SustainTiming.x, age);
                float front = lerp(1.08, -.08, conversion);
                float cover = smoothstep(front - .06, front + .06, phase);
                float tick = (age < _Identity.z) ? smoothstep(0., .036, tickAge)
                    * (1. - smoothstep(_SustainTiming.w * .33, _SustainTiming.w, tickAge)) : 0.;
                float pulseAge = saturate(tickAge / _SustainTiming.y);
                float travel = Ease(pulseAge);
                float pulse = age < _Identity.z ? step(0., edge) * Band(edge - travel * _SustainTiming.z * _Dimensions.x,
                    radius * (.033 + .041 * travel)) * (1. - smoothstep(.08, 1., pulseAge)) : 0.;
                float outline = (Band(edge, radius * .030) + Band(edge, radius * .09) * .58) * cover;
                float body = (1. - smoothstep(-radius * .09, 0., edge)) * cover;
                float3 ink = lerp(_Tint.rgb, _Hot.rgb, .44) * (outline * (.24 + .62 * tick) + pulse * .9);
                float alpha = 0.;
                if (body > .001)
                {
                    float2 loc = Unstretch(p);
                    [unroll] for (int sheet = 0; sheet < 3; ++sheet)
                    {
                        float harmonic = FaultLines(loc, age, sheet);
                        float opacity = body * (.11 + harmonic * .24);
                        float3 current = lerp(_Tint.rgb, _Hot.rgb, harmonic * .22) * (.35 + harmonic * 1.2 + tick * .85);
                        ink = ink * (1. - opacity) + current * opacity;
                        alpha += (1. - alpha) * opacity;
                    }
                }
                return float4(ink, alpha) * fade;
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
                        float r = length(input.uv * 2. - 1.);
                        float halo = Band(r, 1.) * .68;
                        float core = Band(r, .55) * .78;
                        rgb = (input.color.rgb * halo + lerp(input.color.rgb, _Hot.rgb, .48) * core)
                            * input.color.a * _Identity.w;
                        break;
                    }
                }
                return half4(rgb * _Dimensions.z, 0.);
            }
            ENDHLSL
        }
    }
}
