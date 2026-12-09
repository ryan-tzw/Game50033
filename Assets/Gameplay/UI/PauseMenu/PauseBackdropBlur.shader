Shader "Hidden/Crescendo/PauseBackdropBlur"
{
    Properties { _MainTex ("Frame", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex BackdropVertex
            #pragma fragment Blur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float2 _BlurRadiusUV;
            // implement fix for pause menu flipping background upside down
            
            // reference:
            // https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/writing-custom/shader-writing/sl/writing-shader-writing-shader-programs-hlsl/sl-platform-differences#check-for-upside-down-render-textures

            v2f_img BackdropVertex(appdata_img vertex)
            {
                v2f_img output = vert_img(vertex);
                #if UNITY_UV_STARTS_AT_TOP
                    output.uv.y = 1.0 - output.uv.y;
                #endif
                return output;
            }

            fixed4 Blur(v2f_img input) : SV_Target
            {
                const int ringCount = 8;
                const float angleStep = 0.5999908;
                float3 color = tex2D(_MainTex, input.uv).rgb;
                // quarter-turn counterparts give each ring equal spread on both screen axes.
                [unroll]
                for (int i = 0; i < ringCount; i++)
                {
                    float angle = i * angleStep;
                    float radius = sqrt((i + 0.5) / ringCount);
                    float2 diskSample = float2(cos(angle), sin(angle)) * radius;
                    float2 offset = diskSample * _BlurRadiusUV;
                    float2 perpendicular = float2(-diskSample.y, diskSample.x) * _BlurRadiusUV;
                    color += tex2D(_MainTex, input.uv + offset).rgb + tex2D(_MainTex, input.uv - offset).rgb;
                    color += tex2D(_MainTex, input.uv + perpendicular).rgb + tex2D(_MainTex, input.uv - perpendicular).rgb;
                }
                return fixed4(color / (4 * ringCount + 1), 1);
            }
            ENDCG
        }
    }
}
