#ifndef CRESCENDO_ADDITIONAL_LIGHTS_HALF_LAMBERT_INCLUDED
#define CRESCENDO_ADDITIONAL_LIGHTS_HALF_LAMBERT_INCLUDED

#ifndef SHADERGRAPH_PREVIEW
#include "../VolumetricFire/FireLightField.hlsl"
#endif

void AddAdditionalLightsHalfLambert_float(float SpecPower, float3 WorldPosition, float3 WorldNormal, float3 WorldView,
    float MainDiffuse, float3 MainSpecular, float3 MainColor, float3 Reflectance, float2 ScreenPosition,
    out float Diffuse, out float3 Specular, out float3 Color)
{
    Diffuse = MainDiffuse;
    Specular = MainSpecular;
    Color = MainColor * (MainDiffuse + MainSpecular);

#ifndef SHADERGRAPH_PREVIEW

    float3 field = SampleFireLightField(WorldPosition) * (0.55 + 0.45 * saturate(WorldNormal.y));

#if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
#endif

#if USE_CLUSTER_LIGHT_LOOP
    // for Forward+ LIGHT_LOOP_BEGIN macro uses inputData.normalizedScreenSpaceUV and inputData.positionWS
    InputData inputData = (InputData)0;

    inputData.normalizedScreenSpaceUV = ScreenPosition;
    inputData.positionWS = WorldPosition;
#endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        // Call the URP additional light algorithm. This will not calculate shadows, since we don't pass a shadow mask value
        Light light = GetAdditionalLight(lightIndex, WorldPosition);

        // the forward light loop uses per-object slots, while shadow and cookie lookups use global indices
        int shadowLightIndex = lightIndex;
        #if !USE_CLUSTER_LIGHT_LOOP
            shadowLightIndex = GetPerObjectLightIndex(lightIndex);
        #endif
        // Manually set the shadow attenuation by calculating realtime shadows
        light.shadowAttenuation = AdditionalLightRealtimeShadow(shadowLightIndex, WorldPosition, light.direction);
        float NdotL = dot(WorldNormal, light.direction);
        float halfLambert = NdotL * 0.5 + 0.5;
        float atten = light.distanceAttenuation * light.shadowAttenuation;
        float thisDiffuse = atten * halfLambert;
        float3 halfAngle = normalize(light.direction + WorldView);
        float spec = pow(saturate(dot(halfAngle, WorldNormal)), SpecPower);
        float3 thisSpecular = spec * Reflectance * atten;
        Diffuse += thisDiffuse;
        Specular += thisSpecular;
        #if defined(_LIGHT_COOKIES)
            float3 cookieColor = SampleAdditionalLightCookie(shadowLightIndex, WorldPosition);
            light.color *= cookieColor;
        #endif
        Color += light.color * (thisDiffuse + thisSpecular);
    LIGHT_LOOP_END
#else
    if (!any(field > 0.0)) return;
#endif // _ADDITIONAL_LIGHTS || _CLUSTER_LIGHT_LOOP

    // Add a diffuse-only local contribution before the shared HDR toon bands.
    Diffuse += Max3(field.r, field.g, field.b);
    Color += field;
    float total = Diffuse + dot(Specular, float3(0.333, 0.333, 0.333));
    Color = total <= 0 ? MainColor : Color / total;

#endif // SHADERGRAPH_PREVIEW
}

void AddAdditionalLightsHalfLambert_half(half SpecPower, half3 WorldPosition, half3 WorldNormal, half3 WorldView,
    half MainDiffuse, half3 MainSpecular, half3 MainColor, half3 Reflectance, half2 ScreenPosition,
    out half Diffuse, out half3 Specular, out half3 Color)
{
    float diffuse;
    float3 specular, color;
    AddAdditionalLightsHalfLambert_float(SpecPower, WorldPosition, WorldNormal, WorldView, MainDiffuse, MainSpecular,
        MainColor, Reflectance, ScreenPosition, diffuse, specular, color);
    Diffuse = diffuse;
    Specular = specular;
    Color = color;
}

#endif
