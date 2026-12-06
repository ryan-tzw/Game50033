Shader "Game50033/Resonance/Unified Shaped Aura"
{
    Properties
    {
        _ShapeMask("Mesh silhouette / edge distance", 2D) = "white" {}
        _ShapeBounds("Silhouette centre and half extents XZ", Vector) = (0,0,1,1)
        _DiamondMode("Exact burst mask", Float) = 1
        _EdgeWidth("Hollow contour width in mask pixels", Float) = 3
        _EnergyColor("Instrument hue", Color) = (0.95,0.22,0.32,1)
        _GoldColor("Activation energy", Color) = (1,0.88,0.62,1)
        _LayerOpacity("Current opacity", Range(0,1)) = 0.85
        _BackgroundLayerOpacity("Body opacity", Range(0,1)) = 0.34
        _Emission("Emission", Float) = 1.4
        _BrightnessBands("Brightness bands", Float) = 3
        _Density("Current density", Float) = 1.2
        _NoiseScale("Current scale", Float) = 4
        _FlowSpeed("Current speed", Float) = 0.55
        _Turbulence("Turbulence", Float) = 0.8
        _InnerRadius("Hollow diamond inner fraction", Range(0.5,0.95)) = 0.79
        _DiamondExtents("Diamond X/Z extents", Vector) = (0.96,1.25,0,0)
        _Fill("Linear interior completion", Range(0,1)) = 0
        _Gold("White-gold completion", Range(0,1)) = 0
        _Discharge("Discharge phase / mesh concealed by eruption", Range(0,1)) = 0
        _HueRetention("Instrument hue at completed edge", Range(0,1)) = 0.68
        _CoreWhiteness("Brilliant energy core", Range(0,1)) = 0.8
        _Opacity("Opacity", Range(0,1)) = 1
        _Clock("Preview flow clock", Float) = 0
        _FillDirection("Absorption direction X/Z", Vector) = (0,-1,0,0)
        _ShockTex("Downloaded shockwave sheet", 2D) = "black" {}
        _ShockRect("Shockwave frame UV", Vector) = (0,0,1,1)
        _ShockRadius("Diamond pressure radius", Float) = 1
        _ShockStrength("Pressure highlight", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ShapeMask); SAMPLER(sampler_ShapeMask);
            TEXTURE2D(_ShockTex); SAMPLER(sampler_ShockTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _EnergyColor, _GoldColor;
                float _LayerOpacity, _BackgroundLayerOpacity, _Emission, _BrightnessBands;
                float _Density, _NoiseScale, _FlowSpeed, _Turbulence, _InnerRadius;
                float4 _DiamondExtents, _FillDirection, _ShockRect;
                float4x4 _AuraWorldToLocal;
                float _Fill, _Gold, _Discharge, _Opacity, _Clock, _ShockRadius, _ShockStrength;
                float _HueRetention, _CoreWhiteness, _DiamondMode, _EdgeWidth;
                float4 _ShapeBounds;
            CBUFFER_END
            struct A { float3 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; };
            V Vert(A input) { V o; o.positionWS=TransformObjectToWorld(input.positionOS); o.positionCS=TransformWorldToHClip(o.positionWS);return o; }

            // field noise/warp and banded currents, sampled in the diamond's own frame
            float Hash(float2 p)
            {
                float3 h=frac(float3(p.xyx)*0.1031);h+=dot(h,h.yzx+33.33);return frac((h.x+h.y)*h.z);
            }
            float Noise(float2 p)
            {
                float2 cell=floor(p);float2 f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }
            half4 Frag(V input):SV_Target
            {
                float2 local=mul(_AuraWorldToLocal,float4(input.positionWS,1)).xz;
                float2 diamond=local/max(_DiamondExtents.xy,0.001);
                float radius=abs(diamond.x)+abs(diamond.y);
                float2 shapeUV=(local-_ShapeBounds.xy)/max(_ShapeBounds.zw*2,0.001)+0.5;
                half2 mask=SAMPLE_TEXTURE2D(_ShapeMask,sampler_ShapeMask,shapeUV).rg;
                if(_DiamondMode>0.5)clip(1.0002-radius);
                else { clip(mask.r-0.5); radius=1-saturate(mask.g*255/max(_EdgeWidth*5,1)); }
                float extent=max(abs(_FillDirection.x)*_DiamondExtents.x,abs(_FillDirection.y)*_DiamondExtents.y);
                float front=saturate((dot(local,_FillDirection.xy)+extent)/max(0.001,2*extent));
                float filled=_Fill>=0.9999?1:(_Fill>0?step(front,_Fill):0);
                float hollow=_DiamondMode>0.5?step(_InnerRadius,radius):1-step(_EdgeWidth/255,mask.g);
                clip(max(hollow,filled)-0.001);
                float time=_Clock*_FlowSpeed;
                float2 p=local*_NoiseScale+float2(cos(0.4),sin(0.4))*time*0.85;
                float2 warp=float2(Noise(p*0.63+time*float2(0.11,-0.08)),Noise(p*0.63+float2(9.2,14.7)-time*float2(0.06,0.09)));
                float field=Noise(p+(warp-0.5)*_Turbulence*2);
                float ridge=1-abs(field*2-1);
                float width=clamp(_Density*0.1,0.015,0.35);
                float currents=smoothstep(1-width*2,1-width*0.25,ridge);
                float concentration=smoothstep(0.12,0.8,warp.x*0.6+warp.y*0.4);
                float energy=(currents*0.9+0.08)*concentration;
                float bands=max(2,_BrightnessBands)-1;
                float brightness=floor(saturate(currents)*bands+0.5)/bands;
                half3 color=_EnergyColor.rgb*(0.35+brightness*0.85)*_Emission;
                float alpha=saturate(_BackgroundLayerOpacity+energy*_LayerOpacity);
                float rim=step(0.96,radius);
                color=lerp(color,lerp(_EnergyColor.rgb,_GoldColor.rgb,0.25)*_Emission,rim*0.65);
                float core=1-smoothstep(0.12,0.82,radius);
                float goldAmount=lerp(1-_HueRetention,1,core);
                half3 completed=lerp(_GoldColor.rgb,half3(1,1,1),core*_CoreWhiteness)*(1+brightness*0.2);
                color=lerp(color,completed,filled*_Gold*goldAmount);
                alpha=lerp(alpha,0.9,filled);

                // Remap the downloaded ring into this same diamond. No circular overlay or extra aura geometry.
                float2 radial=length(diamond)>0.0001?normalize(diamond)*radius:0;
                float2 shockUV=radial/max(_ShockRadius,0.01)*0.5+0.5;
                float inside=step(0,shockUV.x)*step(shockUV.x,1)*step(0,shockUV.y)*step(shockUV.y,1);
                half shock=SAMPLE_TEXTURE2D(_ShockTex,sampler_ShockTex,_ShockRect.xy+saturate(shockUV)*_ShockRect.zw).a;
                float pressure=sqrt(shock)*inside*_ShockStrength;
                color+=_GoldColor.rgb*pressure;
                alpha=saturate(alpha+pressure*0.5);

                // The intact structure is switched off behind the animated combustion impact.
                // No pixel dissolve, reverse fill, or fading to a grey slab.
                return half4(color,alpha*_Opacity*_EnergyColor.a);
            }
            ENDHLSL
        }
    }
}
