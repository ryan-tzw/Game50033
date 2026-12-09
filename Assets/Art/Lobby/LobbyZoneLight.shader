Shader "Game50033/Lobby/Zone Title Light"
{
    Properties
    {
        [PerRendererData] _GlyphAtlas ("Glyph Atlas", 2D) = "white" {}
        _ZoneTint ("Zone Tint", Color) = (0.94, 0.51, 0.42, 1)
        _Highlight ("Highlight", Color) = (0.95, 0.89, 0.81, 1)
        _LightBands ("Intensity, Spacing, Speed, Levels", Vector) = (0.2, 0.17, 0.12, 4)
        _Opacity ("Opacity", Range(0, 1)) = 0.94
        _OverprintColour ("Overprint Colour", Color) = (0.94, 0.51, 0.42, 1)
        _OutlineColour ("Outline Colour", Color) = (0.1098, 0.0902, 0.1333, 1)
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
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_GlyphAtlas);
            SAMPLER(sampler_GlyphAtlas);

            CBUFFER_START(UnityPerMaterial)
                half4 _ZoneTint, _Highlight, _OverprintColour, _OutlineColour;
                float4 _LightBands;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                float2 glyphKind : TEXCOORD1;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float height : TEXCOORD1;
                float2 glyphKind : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.height = input.position.y;
                output.uv = input.uv;
                output.glyphKind = input.glyphKind;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.glyphKind.x > .5)
                {
                    float2 p = abs(input.uv * 2 - 1);
                    float d = p.x + p.y;
                    float feather = max(.08, fwidth(d) * .5);
                    float shape = 1 - smoothstep(.94 - feather, .94 + feather, d);
                    float inset = 1 - smoothstep(.48 - feather, .48 + feather, d);
                    bool ready = input.glyphKind.x > 2.5;
                    float alpha = ready ? shape : (shape - inset) * (input.glyphKind.x > 1.5 ? .75 : .38);
                    return half4(ready ? _Highlight.rgb : _ZoneTint.rgb, alpha * _Opacity);
                }

                half coverage = SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas, input.uv).a;
                clip(coverage - .025);
                if (input.glyphKind.y > .5)
                {
                    half4 colour = input.glyphKind.y > 1.5 ? _OutlineColour : _OverprintColour;
                    return half4(colour.rgb, colour.a * coverage * _Opacity);
                }
                float stride = max(.025, _LightBands.y);
                float wave = .5 + .5 * cos(TWO_PI * (input.height - _Time.y * _LightBands.z) / stride);
                float levels = max(1, round(_LightBands.w) - 1);
                float band = round(wave * levels) / levels;
                half3 ink = lerp(_Highlight.rgb, _ZoneTint.rgb, .21);
                ink = lerp(ink, _Highlight.rgb, band * _LightBands.x);
                return half4(ink * (1 + band * _LightBands.x * .34), coverage * _Opacity);
            }
            ENDHLSL
        }
    }
}
