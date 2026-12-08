Shader "Crescendo/Boss Telegraph"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Rendering/BossWarningShading.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TelegraphColor;
                float4 _WarningShape; // kind, width or radius, length or opening angle, side edge flag
                float4 _WarningFill; // reveal progress, opacity, flash, reserved
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float across = abs(uv.y * 2 - 1);
                float order = 0;
                if (_WarningShape.x == 1)
                {
                    float halfWidth = _WarningShape.y * .5;
                    float sideways = abs(uv.x * 2 - 1);
                    float toEnd = min(uv.y, 1 - uv.y) * _WarningShape.z;
                    across = _WarningShape.w > .5 ? sideways : max(sideways, saturate(1 - toEnd / halfWidth));
                    order = uv.y;
                }
                else if (_WarningShape.x >= 2)
                {
                    float2 localPoint = uv * 2 - 1;
                    order = length(localPoint);
                    across = order;
                    clip(1 - order);
                    if (_WarningShape.x == 3 && _WarningShape.z < PI)
                    {
                        float angle = order > .0001 ? abs(atan2(localPoint.x, localPoint.y)) : 0;
                        float side = _WarningShape.z - angle;
                        clip(side);
                        if (_WarningShape.w > .5)
                            across = max(across, angle / _WarningShape.z);
                    }
                }

                clip(_WarningFill.x - order);
                half4 color = _TelegraphColor;
                color.rgb = lerp(color.rgb, lerp(color.rgb, color.rrr, .6) * 1.25, _WarningFill.z);
                return BossWarningInk(color, across) * (BossWarningEdge(across) * _WarningFill.y);
            }
            ENDHLSL
        }
    }
}
