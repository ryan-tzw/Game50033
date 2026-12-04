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
            #pragma vertex vert_img
            #pragma fragment Blur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float2 _BlurRadiusUV;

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
