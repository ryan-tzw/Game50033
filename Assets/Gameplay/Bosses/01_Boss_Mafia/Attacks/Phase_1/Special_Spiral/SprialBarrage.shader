Shader "Game50033/SpiralBarrage"
{
    Properties
    {
        [MainColor] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (1, 0.12, 0.1, 1)
        [HDR] _InnerColor ("Inner Color", Color) = (1, 0.85, 0.3, 1)

        [Header(Copy these from SpecialSpiralAttack)]
        _Arms ("Number Of Points", Float) = 2
        _Radius ("Radius", Float) = 15
        _Amplitude ("Amplitude", Float) = 1.5
        _Frequency ("Frequency", Float) = 2
        _WaveAngle ("Wave Angle", Float) = 90

        [Header(Line up with the lines)]
        _AngleOffset ("Angle Offset (deg)", Float) = 0
        [Toggle] _MirrorWave ("Mirror Wave", Float) = 0

        [Header(Bullets)]
        _BulletSpeed ("Bullet Speed (radius/s)", Float) = 0.6
        _FireInterval ("Fire Interval (s)", Float) = 0.1
        _BulletSize ("Bullet Size", Range(0.005, 0.2)) = 0.04
        _InnerSize ("Inner Size", Range(0, 1)) = 0.55
        _FadeStart ("Fade Start", Range(0, 1)) = 0.8
        _PixelResolution ("Pixel Resolution (0 = off)", Float) = 128
        _StartTime ("Start Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _OuterColor;
                float4 _InnerColor;
                float _Arms;
                float _Radius;
                float _Amplitude;
                float _Frequency;
                float _WaveAngle;
                float _AngleOffset;
                float _MirrorWave;
                float _BulletSpeed;
                float _FireInterval;
                float _BulletSize;
                float _InnerSize;
                float _FadeStart;
                float _PixelResolution;
                float _StartTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // same formula as CalculateSpirals: straight line + sideways sine wave
            float2 PointOnLine(float2 direction, float2 sideways, float s, float amplitude)
            {
                float wave = sin(s * PI * _Frequency) * amplitude;
                return direction * s + sideways * wave;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // snap to a pixel grid so the dots look like pixel art
                if (_PixelResolution > 0)
                    uv = (floor(uv * _PixelResolution) + 0.5) / _PixelResolution;

                // centre of quad = boss, edge = attack radius
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);

                float t = _Time.y - _StartTime;
                float speed = max(0.001, _BulletSpeed);
                float interval = max(0.001, _FireInterval);
                float amplitude = _Amplitude / max(0.001, _Radius);   // world units -> quad units
                if (_MirrorWave > 0.5) amplitude = -amplitude;

                int arms = (int)clamp(round(_Arms), 1, 8);
                float sector = 6.2831853 / arms;
                float waveAngle = radians(_WaveAngle);

                // bullets near this radius were fired around this volley
                float nearestVolley = round((t - r / speed) / interval);

                half4 result = 0;

                for (int k = 0; k < 8; k++)
                {
                    if (k >= arms) break;

                    // unity's Y rotation is clockwise from above, so subtract the wave angle
                    float a = radians(_AngleOffset) + k * sector;
                    float2 direction = float2(cos(a), sin(a));
                    float2 sideways = float2(cos(a - waveAngle), sin(a - waveAngle));

                    // the wave pushes bullets off the radius, so check a few volleys either side
                    for (int i = -3; i <= 3; i++)
                    {
                        float fireTime = (nearestVolley + i) * interval;
                        if (fireTime < 0) continue;

                        float age = t - fireTime;
                        if (age < 0) continue;

                        float s = age * speed;              // 0 = boss, 1 = end of line
                        if (s > 1.0) continue;

                        float2 centre = PointOnLine(direction, sideways, s, amplitude);
                        float d = length(p - centre);

                        // bullets start small and grow as they leave the boss
                        float size = _BulletSize * saturate(s / 0.15 + 0.4);
                        if (d > size) continue;

                        float fade = 1.0 - saturate((s - _FadeStart) / max(0.001, 1.0 - _FadeStart));
                        half3 color = d < size * _InnerSize ? _InnerColor.rgb : _OuterColor.rgb;
                        result = half4(color, fade);
                    }
                }

                // tint / fade from material.color and the SpriteRenderer colour
                result *= _Color * input.color;

                clip(result.a - 0.01);
                return result;
            }
            ENDHLSL
        }
    }
}