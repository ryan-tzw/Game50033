Shader "Game50033/Lobby/Zone Aurora"
{
    Properties
    {
        _ZoneTint ("Zone Tint", Color) = (0.94, 0.51, 0.42, 1)
        _Highlight ("Highlight", Color) = (0.95, 0.89, 0.81, 1)
        _Geometry ("Radius, Height, Halo Half Width, Floor Height", Vector) = (1.35, 0.85, 0.24, 0.12)
        _State ("Progress, Crest Enabled, Pulse, Visibility", Vector) = (0, 0, 0, 1)
        _Rings ("Upward Speed, Count, Ring Width, Crest Width", Vector) = (1, 2.8, 0.19, 0.17)
        _Style ("Intensity, Idle Halo, Stylisation, Light Levels", Vector) = (1.1, 0.2, 0.85, 4)
        _CrestIntensity ("Crest Intensity", Float) = 0.16
        _CurtainOpacity ("Curtain Opacity", Range(0, 1)) = 1
        [HideInInspector] _TrainingWisp ("Training Wisp", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZTest LEqual
            ZWrite Off
            Cull Off
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZoneTint, _Highlight;
                float4 _Geometry, _State, _Rings, _Style;
                float _TrainingWisp;
                float _CrestIntensity, _CurtainOpacity;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float halo : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.uv = input.uv;
                output.halo = input.position.y;
                float radialOffset = output.halo * (input.uv.y * 2 - 1) * _Geometry.z;
                float2 xz = input.position.xz * (_Geometry.x + radialOffset);
                float y = _Geometry.w + (1 - output.halo) * input.uv.y * _Geometry.y;
                output.position = TransformObjectToHClip(float3(xz.x, y, xz.y));
                return output;
            }

            float Stepped(float x)
            {
                float count = max(1, _Style.w - 1);
                float y = saturate(x) * count;
                return (floor(y) + smoothstep(.43, .57, frac(y))) / count;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float angle = input.uv.x;
                float v = input.uv.y;
                float progress = _State.x;
                float lit = progress >= 1 ? 1 : progress <= 0 ? 0 :
                    1 - smoothstep(progress - .008, progress + .008, angle);
                float crestEnabled = _State.y * step(.002, progress) * (1 - step(.998, progress));
                float light;
                half3 colour;

                if (input.halo > .5)
                {
                    float d = abs(v - .5) * 2;
                    float core = exp(-d * d * 75);
                    float soft = exp(-d * d * 7.5) * (1 - smoothstep(.65, 1, d));
                    float halo = core * .38 + soft * .14;
                    float edgeDistance = (angle - progress) * 95;
                    light = lerp(halo, Stepped(halo / .52) * .52, _Style.z * .7)
                        * lerp(_Style.y, 1, lit * _CurtainOpacity)
                        + exp(-edgeDistance * edgeDistance) * crestEnabled * core * .35 * _CurtainOpacity;
                    colour = lerp(_ZoneTint.rgb, _Highlight.rgb, lerp(core * .37, Stepped(core * .37), _Style.z));
                }
                else
                {
                    clip(lit * _CurtainOpacity - .0001);
                    float motion = _Time.y * _Rings.x;
                    float fade = 1 - smoothstep(.40, 1, v);
                    float phase = frac(v - motion * .48);
                    float sweep = smoothstep(.10, .25, phase) * (1 - smoothstep(.30, .48, phase));
                    float bandPhase = frac(v * _Rings.y - motion * .9);
                    float band = 1 - smoothstep(_Rings.z * (.10 / .19), _Rings.z, abs(bandPhase - .5));
                    float crest = 1 - smoothstep(_Rings.w * (.015 / .17), _Rings.w, frac(progress - angle + 1));
                    float curtain = max(.20 + .06 * sweep, .05 + .22 * band);
                    float value = fade * (curtain + crest * crestEnabled * _CrestIntensity);
                    light = (lerp(value, Stepped(value / .40) * .40, _Style.z * .72)
                        + exp(-v * 15) * .075) * lit * _CurtainOpacity;
                    colour = lerp(_Highlight.rgb, _ZoneTint.rgb, lerp(v, Stepped(v), _Style.z));
                }

                if (_TrainingWisp > .5)
                {
                    float sweep = .60 + .22 * sin((angle * 13 - _Time.y * .38) * 6.283185)
                        + .18 * sin((angle * 23 + _Time.y * .57) * 6.283185);
                    light *= lerp(sweep, .70 + .30 * sweep, input.halo);
                }
                return half4(colour * light * _Style.x * (1 + _State.z * .55) * _State.w, 0);
            }
            ENDHLSL
        }
    }
}
