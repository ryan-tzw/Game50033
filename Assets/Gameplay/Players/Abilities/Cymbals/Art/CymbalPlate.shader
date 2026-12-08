// Held cymbal plate (rotated sprite quad, see CymbalPlates.cs).
// Scene lighting treats the plate as facing the camera, exactly like the character and weapon sprites, so a
// plate turned away from the sun never goes darker than the character holding it. The 3D turn is sold by a
// stepped, camera-relative shine instead: a fixed "studio light" in view space lights a faked domed surface,
// quantised to the texture's pixel grid and to a few bands, so it reads as pixel-art metal in every scene.
Shader "Game50033/Cymbal Plate"
{
    Properties
    {
        [MainTexture] _BaseMap("Face", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5

        [Header(Shine (camera relative, ignores scene lights))]
        _ShineColor("Shine Colour", Color) = (1, 0.96, 0.78, 1)
        _ShineStrength("Shine Strength", Range(0, 2)) = 0.75
        _ShineDirection("Shine Direction (view space, +Z toward camera)", Vector) = (-0.45, 0.65, 0.6, 0)
        _ShineSharpness("Shine Sharpness", Range(1, 64)) = 6
        _ShineWhiteness("Shine Whiteness", Range(0, 1)) = 0.5
        [IntRange] _ShineSteps("Shine Bands", Range(1, 6)) = 3
        _Dome("Dome Curvature", Range(0, 2)) = 0.9

        [Header(Turn shading)]
        _TurnShade("Edge-on Darkening", Range(0, 1)) = 0.3
        [IntRange] _TurnSteps("Turn Shade Bands", Range(1, 6)) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseMap_TexelSize;
            half4 _BaseColor;
            half _Cutoff;
            half4 _ShineColor;
            half _ShineStrength;
            float4 _ShineDirection;
            half _ShineSharpness;
            half _ShineWhiteness;
            half _ShineSteps;
            half _Dome;
            half _TurnShade;
            half _TurnSteps;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float2 positionOS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = TransformObjectToWorldDir(float3(1, 0, 0));
                output.bitangentWS = TransformObjectToWorldDir(float3(0, 1, 0));
                output.positionOS = input.positionOS.xy;
                return output;
            }

            // snaps to the nearest of `steps` bands; 1 band leaves the value continuous.
            half Band(half value, half steps)
            {
                return steps <= 1 ? value : floor(saturate(value) * steps) / (steps - 1);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 face = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(face.a - _Cutoff);

                // scene lighting: same billboard normal as the character sprites (view +Z, toward the camera).
                float3 billboardNormal = TransformViewToWorldDir(float3(0, 0, 1), true);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = billboardNormal;
                inputData.viewDirectionWS = viewDir;
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
                inputData.bakedGI = SampleSH(billboardNormal);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = face.rgb;
                surface.alpha = 1;
                surface.occlusion = 1;
                half3 color = UniversalFragmentPBR(inputData, surface).rgb;

                // the visible side of the plate (the quad has a separate back face with its own normal).
                float3 normal = normalize(input.normalWS);
                if (dot(normal, viewDir) < 0) normal = -normal;

                // turn shading: a plate seen edge-on drops a band or two, so its tilt reads even without shine.
                half facing = saturate(dot(normal, viewDir));
                color *= lerp(1 - _TurnShade, 1, Band(facing, _TurnSteps));

                // shine: fake a domed face per texel so the highlight slides across the plate as it turns.
                float2 texels = max(_BaseMap_TexelSize.zw, 1);
                float2 radial = ((floor((input.positionOS + 0.5) * texels) + 0.5) / texels - 0.5) * 2;
                float3 domed = normalize(normal + (normalize(input.tangentWS) * radial.x + normalize(input.bitangentWS) * radial.y) * _Dome);
                float3 shineDir = normalize(TransformViewToWorldDir(_ShineDirection.xyz, true));
                float3 halfway = normalize(shineDir + viewDir);
                half shine = pow(saturate(dot(domed, halfway)), _ShineSharpness);
                // the glint keeps some of the metal's own colour so it reads as polished brass, not a white decal.
                color += _ShineColor.rgb * lerp(face.rgb, 1, _ShineWhiteness) * (_ShineStrength * Band(shine, _ShineSteps));

                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                output.positionCS = ApplyShadowClamping(positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
