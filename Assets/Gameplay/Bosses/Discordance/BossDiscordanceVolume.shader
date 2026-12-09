Shader "Crescendo/Boss Discordance Volume"
{
    Properties
    {
        [HideInInspector] [NoScaleOffset] _DiscordanceSprite ("Discordance sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Discordance Volume"
            Tags { "LightMode"="CrescendoVolumetricFire" }
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "BossDiscordanceSprite.hlsl"

            TEXTURE2D_X_FLOAT(_CrescendoFireDepth);
            float4 _CrescendoFireGrid;
            CBUFFER_START(UnityPerMaterial)
                float4x4 _VolumeWorldToLocal;
                float4 _ShellShape, _ShellNoise, _ShellMotion, _ShellLook;
                float4 _BossPivot, _BossImageX, _BossImageY, _BossLocalPivot, _BossDepthX, _BossDepthY;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            float VolumeHash(float3 p)
            {
                p = frac(p * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float VolumeNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 a = float4(VolumeHash(i), VolumeHash(i + float3(0, 1, 0)),
                VolumeHash(i + float3(0, 0, 1)), VolumeHash(i + float3(0, 1, 1)));
                float4 b = float4(VolumeHash(i + float3(1, 0, 0)), VolumeHash(i + float3(1, 1, 0)),
                VolumeHash(i + float3(1, 0, 1)), VolumeHash(i + float3(1, 1, 1)));
                float4 k = lerp(a, b, f.x);
                return lerp(lerp(k.x, k.y, f.y), lerp(k.z, k.w, f.y), f.z);
            }
            // Parameters match the approved Study 28 settings in DiscordanceVisuals.
            #define volDensity _ShellShape.x
            #define volSize _ShellShape.y
            #define volReach _ShellShape.z
            #define volTaper _ShellShape.w
            #define volTexture _ShellNoise.x
            #define volDetailScale _ShellNoise.y
            #define volEdge _ShellNoise.z
            #define volSoft _ShellNoise.w
            #define volTime _ShellMotion.x
            #define volBreakup _ShellMotion.y
            #define volWispSpread _ShellMotion.z
            #define volAgitation _ShellMotion.w
            float3 VolumeRadii() { return float3(1.10, 1.43, .91) * volSize; }
            float3 VolumeCentre() { return float3(0, .11, 0); }
            // Actual spatial density: a rounded base, smaller upper-edge deformation, and upward-advected currents.
            float4 EvaluateDensity(float3 x, out float distance, out float crown)
            {
                float3 q = (x - VolumeCentre()) / VolumeRadii();
                float r = length(q);
                distance = 10;
                crown = 0;
                // The interval is bounded by the enclosing ellipsoid. Skip empty slices of the plume before noise.
                if (r > 2.20 || q.y > .56 + volReach * .90 + .02 || q.y < -1.04) return 0;
                float tm = volTime;
                float upper = smoothstep(-.22, .70, q.y);
                // Advected, spatially coherent bends: wisps fan sideways instead of all converging on a fixed crown.
                float h = max(0., q.y + .25);
                float2 drift = float2(VolumeNoise(float3(q.xz * 1.5, q.y * 1.6 - tm * .75)) - .5,
                    VolumeNoise(float3(q.zx * 1.5 + 7.1, q.y * 1.5 - tm * .64)) - .5);
                float2 bend = drift * volWispSpread * h * .78
                    + float2(sin(q.y * 3.6 - tm * 1.1), cos(q.y * 2.9 - tm * .86)) * .09 * h * volWispSpread;
                float2 v = q.xz - bend;
                float rr = length(v);
                float2 dir = v / max(rr, .001);
                float a = atan2(dir.y, dir.x + 1e-6);
                // Break the crown into unequal moving tongues, while retaining the rounded lower body.
                float phase = a * 7. + .85 * sin(a * 3. + tm * .63) + q.y * .85 + tm * .35;
                float peak = pow(.5 + .5 * cos(phase), 1.35);
                float variation = VolumeNoise(float3(dir * 2.4, tm * .24));
                float height = .56 + volReach * (.12 + .58 * peak + .20 * variation);

                float lift = clamp((q.y + .32) / max(.30, height + .32), 0., 1.5);
                float taper = clamp(volTaper, 0., 1.);
                float outer = .97 + volWispSpread * .16 * smoothstep(.04, .78, lift) - (.23 + .20 * taper) * pow(lift, 1.7);
                float wav = (VolumeNoise(float3(dir * 5.8, q.y * 3.4 - tm * 1.1)) - .5) * .30 * volEdge;
                outer += wav * upper;
                // Above the base, a narrowing annular sheet becomes individual curling tongues.
                float streamCenter = outer * .73 + .10 * sin(a * 3. + q.y * 5. - tm * .9) * smoothstep(.25, .8, lift);
                float streamWidth = lerp(outer * .47, .045 + .06 * (1. - taper), smoothstep(.18, 1., lift));
                float side = lerp(rr / max(.13, outer), 1. + (abs(rr - streamCenter) - streamWidth) * 2.6, smoothstep(.05, .76, lift));
                float vertical = 1. + (q.y - height) * 1.75;
                float plume = max(side, vertical);
                float d = lerp(r, plume, smoothstep(-.55, -.03, q.y));
                // Thin broken channels at the upper edge, with no uniform cap.
                float fissure = smoothstep(.24, .74, lift) * (1. - peak) * volBreakup;
                d += fissure * .28;
                distance = d;
                crown = upper;
                float envelope = 1 - smoothstep(1 - volSoft * .42, 1.015, d);
                if (envelope < .001) return 0;
                float3 p = q * float3(5.2, 2.65, 5.2) * volDetailScale + float3(0., -tm * 1.45, 0.);
                float n = VolumeNoise(p * .62 + float3(4.8, 7.9, 1.2));
                float n2 = VolumeNoise(p * .87 + float3(11.2, 3.5, 9));
                float3 warp = float3(n - .5, (n2 - .5) * .72, n2 - .5) * volAgitation * 2.4;
                float flow = VolumeNoise(p + warp);
                float fine = VolumeNoise((p + warp) * 1.96 + float3(5.1, 2.3, 7.7));
                float ridge = 1. - abs(flow * 2. - 1.);
                float current = smoothstep(.58, .92, ridge) * (.38 + .62 * smoothstep(.21, .77, fine));
                float breakup = smoothstep(.22, .76, n2 * .62 + fine * .38);
                float surge = .74 + .26 * sin(tm * 3.2 + q.y * 7.0 + n * 5.0);
                float outerWeight = smoothstep(.22, .90, r);
                float detail = lerp(.56, .08 + .25 * breakup + current * 1.55, volTexture);
                float den = envelope * volDensity * (.10 + .66 * outerWeight) * detail
                    * (1. - fissure * .63) * lerp(1., surge, clamp(volAgitation * .52, 0., 1.));
                float3 c = lerp(float3(.22, .035, .36), float3(.84, .42, 1.), smoothstep(.13, .83, current));
                c = lerp(c, float3(.94, .71, 1.), smoothstep(.72, 1., current) * .72);
                return float4(c, den);
            }

            float BossSurface(float3 start, float3 direction, float sceneDistance)
            {
                if (_ShellLook.w <= .001) return 0;
                // Reconstruct the image-plane coordinates and the corresponding upright sprite depth.
                float3 normal = UNITY_MATRIX_V[2].xyz;
                float denom = dot(normal, direction);
                if (abs(denom) < .0001) return 0;
                float distance = dot(_BossPivot.xyz - start, normal) / denom;
                float3 offset = start + direction * distance - _BossPivot.xyz;
                float2 local = float2(dot(offset, _BossImageX.xyz), dot(offset, _BossImageY.xyz));
                float3 surface = _BossPivot.xyz + local.x * _BossDepthX.xyz + local.y * _BossDepthY.xyz;
                float expected = dot(surface - start, direction);
                // The scene depth comes from the full-resolution character pass. Allow one low-res
                // pixel of depth mismatch when checking the sprite against that depth sample.
                float tolerance = .012 + (abs(ddx(expected)) + abs(ddy(expected))) * .65;
                if (abs(expected - sceneDistance) > tolerance) return 0;
                return DiscordanceSpriteAlpha(local + _BossLocalPivot.xy) * _ShellLook.w;
            }

            float4 IntegrateVolume(float3 origin, float3 direction, float occluder, float onBoss)
            {
                float3 radii = VolumeRadii();
                float3 ro = (origin - VolumeCentre()) / radii;
                float3 rd = direction / radii;
                float A = dot(rd, rd), B = dot(ro, rd), C = dot(ro, ro) - 2.20 * 2.20;
                float disc = B * B - A * C;
                if (disc <= 0) return 0;

                float k = sqrt(disc);
                float enter = max(0, (-B - k) / A);
                float exit = (-B + k) / A;
                float finish = min(exit, occluder);
                if (finish <= enter) return 0;

                const int steps = 48;
                float dt = (finish - enter) / steps;
                float opticalStep = dt * length(direction) * 2.8;
                float nearest = 10, top = 0;
                float4 acc = 0;
                UNITY_LOOP for (int i = 0; i < steps; i++)
                {
                    float3 p = origin + direction * (enter + (i + .5) * dt);
                    float distance, crown;
                    float4 density = EvaluateDensity(p, distance, crown);
                    if (distance < nearest) { nearest = distance; top = crown; }
                    float a = (1 - acc.a) * (1 - exp(-density.a * opticalStep));
                    acc += float4(density.rgb * a, a);
                    if (acc.a > .995) break;
                }

                float3 rgb = acc.rgb / max(acc.a, .00001);
                if (_ShellLook.x > 1.5 && acc.a > .0001)
                {
                    // Quantise the integrated straight colour, then premultiply for the shared composite.
                    float shade = saturate((rgb.r - .22) / .72);
                    float count = max(1, floor(_ShellLook.x + .5) - 1);
                    float v = shade * count;
                    float band = (floor(v) + smoothstep(.42, .58, frac(v))) / count;
                    rgb = lerp(float3(.22, .035, .36), float3(.84, .42, 1), min(1, band / .86));
                    rgb = lerp(rgb, float3(.94, .71, 1), smoothstep(.86, 1, band));
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = SRGBToLinear(rgb);
                #endif
                float tint = onBoss * _ShellLook.z;
                float alpha = acc.a * lerp(1, .62 * _ShellLook.z, onBoss);
                float4 result = float4(rgb * alpha, alpha);

                if (finish >= exit - .001 && _ShellLook.y > 0)
                {
                    float rim = smoothstep(.87, .975, nearest) * (1 - smoothstep(.995, 1.035, nearest))
                        * smoothstep(.012, .16, acc.a);
                    float a = min(.45, rim * _ShellLook.y * (.26 + .74 * top) * min(1, volDensity));
                    float3 rimColor = float3(.70, .36, .93);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        rimColor = SRGBToLinear(rimColor);
                    #endif
                    result = float4(rimColor * a, a) + result * (1 - a);
                }

                // Approximate the reference's base surface tint as a subtle premultiplied colour,
                // then place the foreground ray result over it once, in this same composite.
                float tintAlpha = tint * (.18 + .82 * acc.a) * .30;
                float3 tintColor = float3(.53, .23, .82);
                #ifndef UNITY_COLORSPACE_GAMMA
                    tintColor = SRGBToLinear(tintColor);
                #endif
                return result + float4(tintColor * tintAlpha, tintAlpha) * (1 - result.a);
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = position.xy * _CrescendoFireGrid.zw;
                float depth = SAMPLE_TEXTURE2D_X_LOD(_CrescendoFireDepth, sampler_PointClamp, uv, 0).r;
                #if UNITY_REVERSED_Z
                    const float nearDepth = 1, farDepth = 0;
                #else
                    const float nearDepth = UNITY_NEAR_CLIP_VALUE, farDepth = 1;
                    depth = lerp(nearDepth, farDepth, depth);
                #endif
                float3 start = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 end = ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP);
                float3 direction = normalize(end - start);
                float3 surface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float sceneDistance = dot(surface - start, direction);
                float onBoss = BossSurface(start, direction, sceneDistance);
                return IntegrateVolume(mul(_VolumeWorldToLocal, float4(start, 1)).xyz,
                    mul((float3x3)_VolumeWorldToLocal, direction), sceneDistance, onBoss);
            }
            ENDHLSL
        }
        UsePass "Crescendo/Volumetric Fire/COMPOSITE FIRE"
    }
}
