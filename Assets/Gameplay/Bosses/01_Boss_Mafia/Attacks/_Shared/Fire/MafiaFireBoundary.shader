Shader "Crescendo/Mafia Fire Boundary"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Footprint; // kind, radius or length, inner radius or start width, end width
                float4 _Boundary; // rim width, fill, warning progress, outline-only
                float4 _Arena;
                float2 _Wave; // amplitude and half-waves
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 footprint : TEXCOORD0; float2 world : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.footprint = input.positionOS.xz;
                output.world = TransformObjectToWorld(input.positionOS).xz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.footprint;
                float radius = length(p);
                float edge = _Footprint.y - radius;
                float order = radius / _Footprint.y;
                if (_Footprint.x > 1.5)
                {
                    order = saturate(p.y / _Footprint.y);
                    float center = sin(order * _Wave.y * PI) * _Wave.x;
                    float width = lerp(_Footprint.z, _Footprint.w, order);
                    edge = min(min(p.y, _Footprint.y - p.y), width - abs(p.x - center));
                }
                else if (_Footprint.x > 0.5)
                {
                    edge = min(edge, radius - _Footprint.z);
                    order = (1.0 - order) / max(.001, 1.0 - _Footprint.z / _Footprint.y);
                }
                if (_Arena.z > _Arena.x)
                {
                    float2 arenaEdge = min(input.world - _Arena.xy, _Arena.zw - input.world);
                    edge = min(edge, min(arenaEdge.x, arenaEdge.y));
                }
                clip(edge);
                if (_Boundary.w > 0.5) clip(_Boundary.x - edge);
                float band = floor(saturate(edge / (_Boundary.x * 8.0)) * 5.0) / 5.0;
                float alpha = _Boundary.y * (1.0 - band * .32);
                if (_Boundary.z >= 0.0 && order <= _Boundary.z) alpha += .15;
                if (edge < _Boundary.x) return half4(1, .22, .29, .95);
                return half4(lerp(float3(.86,.12,.19), float3(.64,.035,.065), band), alpha);
            }
            ENDHLSL
        }
    }
}
