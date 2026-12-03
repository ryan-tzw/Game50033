Shader "Crescendo/Boss3/Club Haze"
{
    Properties
    {
        _BeamColour ("Colour and Opacity", Color) = (0.5, 0.4, 1, 0.22)
        _BeamSoftness ("Softness", Range(0.05, 1)) = 0.75
        _BeamNoise ("Noise Strength", Range(0, 1)) = 0.3
        [HideInInspector] _BeamTime ("Animation Time", Float) = 0
        [HideInInspector] _BeamFloor ("Floor Height", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColour;
                half _BeamSoftness;
                half _BeamNoise;
                float _BeamTime;
                float _BeamFloor;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
            };

            Varyings Vertex(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionOS = positionOS;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half FragmentNoise(float3 positionWS)
            {
                // Low-frequency crossing wisps keep the noise continuous in motion.
                float t = _BeamTime * 0.76;
                half slow = sin(dot(positionWS, float3(1.15, 0.62, 0.84)) + t);
                half detail = sin(dot(positionWS, float3(-1.9, 0.31, 1.27)) - t * 0.67 + slow);
                return 0.5 + 0.3 * slow + 0.2 * detail;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float distanceAlongBeam = saturate(input.positionOS.z);
                float2 radial = input.positionOS.xy * rsqrt(max(dot(input.positionOS.xy, input.positionOS.xy), 0.00001));
                float3 normalWS = TransformObjectToWorldNormal(float3(radial, -1.0));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normalWS, view));
                half rim = smoothstep(0.0, _BeamSoftness, facing);

                half tip = smoothstep(0.0, 0.075, distanceAlongBeam);
                half end = 1.0 - smoothstep(0.56, 1.0, distanceAlongBeam);
                half floorFade = smoothstep(0.0, 1.35, input.positionWS.y - _BeamFloor);
                half wisps = lerp(1.0, FragmentNoise(input.positionWS), _BeamNoise);
                return half4(_BeamColour.rgb, _BeamColour.a * rim * tip * end * floorFade * wisps);
            }
            ENDHLSL
        }
    }
}
