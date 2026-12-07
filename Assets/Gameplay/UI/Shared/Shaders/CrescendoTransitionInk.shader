Shader "Hidden/Crescendo/TransitionInk"
{
    Properties { _MainTex ("UI Subtree", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend One Zero
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _UIE_OUTPUT_LINEAR
            #include "UnityCG.cginc"
            #include "UnityUIEFilter.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Shape; // origin, noise frequency, noise amplitude
            float4 _Dots;  // spacing, maximum radius ratio, edge width, scene spatial delay
            float4 _Wipe;  // direction, scene mode, progress
            float4 _Fringe; // accent colour and outline width in UI units
            float _PixelsPerPoint;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation uint rectIndex : TEXCOORD1;
            };

            Varyings Vert(FilterVertexInput input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.rectIndex = GetFilterRectIndex(input);
                return output;
            }

            float InkDistance(float2 offset)
            {
                if (_Wipe.z < -0.5)
                    return offset.x + _Dots.x * _Shape.w * sin(offset.y / _Dots.x * _Shape.z);
                float angle = atan2(offset.y, offset.x + 0.0001);
                float phase = angle * _Shape.z;
                float variation = 0.57 * sin(phase + 0.7)
                    + 0.27 * sin(phase + angle * 2.0 - 1.1)
                    + 0.16 * cos(phase + angle * 5.0 + 0.8);
                return length(offset) / (1.0 + _Shape.w * variation);
            }

            float Disc(float2 offset, float radius)
            {
                float aa = max(0.01, 0.65 / _PixelsPerPoint);
                return smoothstep(-aa, aa, radius - length(offset)) * saturate(radius / aa);
            }

            float2 PanelDot(float2 position, float2 centre, float2 origin, float front)
            {
                float2 offset = position - centre;
                // Beyond the antialiased edge of the largest possible dot.
                if (length(offset) >= _Dots.x * _Dots.y + 0.65 / _PixelsPerPoint) return 0.0;
                float delta = InkDistance(centre - origin) - front;
                float ratio = saturate((_Dots.z - delta) / (_Dots.z + _Dots.x * 0.65));
                float radius = _Dots.x * _Dots.y * pow(ratio, 0.85);
                float innerRadius = radius - min(_Fringe.w, radius * 0.42);
                return float2(Disc(offset, radius), Disc(offset, innerRadius));
            }

            float2 PanelMask(float2 pixelPosition, float2 size, float progress)
            {
                bool horizontal = _Wipe.z < -0.5;
                float2 origin = horizontal ? float2(0, 0) : _Shape.xy * size;
                float reach = horizontal ? size.x + _Dots.x : length(max(origin, size - origin)) / (1.0 - _Shape.w);
                float front = lerp(-_Dots.z - _Dots.x, reach + _Dots.x, progress);
                float edge = InkDistance(pixelPosition - origin) - front;
                float aa = 0.65 / _PixelsPerPoint;
                float solid = smoothstep(-aa, aa, -edge);
                if (_Dots.z <= 0.0 || solid >= 1.0) return float2(solid, 0.0);

                float2 centre = (floor(pixelPosition / _Dots.x) + 0.5) * _Dots.x;
                float2 stepToNeighbour = lerp(-_Dots.x, _Dots.x, step(centre, pixelPosition));
                float2 coverage = PanelDot(pixelPosition, centre, origin, front);
                coverage = max(coverage, PanelDot(pixelPosition, centre + float2(stepToNeighbour.x, 0), origin, front));
                coverage = max(coverage, PanelDot(pixelPosition, centre + float2(0, stepToNeighbour.y), origin, front));
                coverage = max(coverage, PanelDot(pixelPosition, centre + stepToNeighbour, origin, front));
                // Clip the ring where it meets the solid reveal and keep the dot's centre in the source colour.
                float outline = max(0.0, coverage.x - max(solid, coverage.y));
                return float2(max(solid, coverage.x) - outline, outline);
            }

            float SceneMask(float2 pixelPosition, float2 size, float progress)
            {
                float2 cell = floor(pixelPosition / _Dots.x);
                float mask = 0.0;
                // Earlier, larger dots may overlap the current cell. Keep their union continuous.
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 centre = (cell + float2(x, y) + 0.5) * _Dots.x;
                        float position = dot(centre / size - 0.5, _Wipe.xy)
                            / (abs(_Wipe.x) + abs(_Wipe.y)) + 0.5;
                        float delay = saturate(position) * _Dots.w;
                        float growth = saturate((progress - delay) / (1.0 - _Dots.w));
                        mask = max(mask, Disc(pixelPosition - centre, growth * _Dots.x * _Dots.y));
                    }
                }
                return mask;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float progress = _Wipe.w;
                if (progress <= 0.0) return 0;
                half4 source = tex2D(_MainTex, input.uv);
                #if _UIE_OUTPUT_LINEAR
                source.rgb = GammaToLinearSpace(source.rgb);
                #endif
                if (progress >= 1.0) return source;
                float4 rect = GetFilterUVRect(input.rectIndex);
                float2 size = abs(rect.zw * _MainTex_TexelSize.zw) / _PixelsPerPoint;
                float2 uv = (input.uv - rect.xy) / rect.zw;
                uv.y = 1.0 - uv.y;
                float2 pixelPosition = uv * size;
                if (_Wipe.z > 0.5) return source * SceneMask(pixelPosition, size, progress);

                float2 mask = PanelMask(pixelPosition, size, progress);
                // Keep the outline inside the subtree silhouette, with solid ink over the translucent panel.
                half outlineAlpha = mask.y * saturate(source.a * 1.25);
                return source * mask.x + half4(_Fringe.rgb * outlineAlpha, outlineAlpha);
            }
            ENDCG
        }
    }
}
