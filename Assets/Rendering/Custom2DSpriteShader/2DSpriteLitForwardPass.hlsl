#ifndef UNIVERSAL_FORWARD_LIT_PASS_INCLUDED
#define UNIVERSAL_FORWARD_LIT_PASS_INCLUDED

#include "SimpleNoise.hlsl"

float3 AdjustSaturation(float3 color, float saturation)
{
    float luminance = dot(color, float3(0.2126729, 0.7151522, 0.0721750));
    return luminance.xxx + saturation.xxx * (color - luminance.xxx);
}

#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS) || defined(_RECEIVE_FILTERED_SPOT_SHADOWS)
    #include "../PlayerShadows/PlayerShadows.hlsl"
#endif
#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS)
    #define MainLightShadow PlayerMainLightShadow
#endif
#ifdef FILTERED_PUNCTUAL_SHADOWS
    #define AdditionalLightShadow FilteredPunctualLightShadow
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#ifdef FILTERED_PUNCTUAL_SHADOWS
    #undef AdditionalLightShadow
#endif
#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS)
    #undef MainLightShadow
#endif

#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#if defined(_PARALLAXMAP)
#define REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR
#endif

#if (defined(_NORMALMAP) || (defined(_PARALLAXMAP) && !defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR))) || defined(_DETAIL)
#define REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR
#endif

// keep this file in sync with LitGBufferPass.hlsl

struct Attributes
{
    float4 positionOS   : POSITION;
    float3 normalOS     : NORMAL;
    float4 tangentOS    : TANGENT;
    float2 texcoord     : TEXCOORD0;
    float2 staticLightmapUV   : TEXCOORD1;
    float2 dynamicLightmapUV  : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv                       : TEXCOORD0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    float3 positionWS               : TEXCOORD1;
#endif

    float3 normalWS                 : TEXCOORD2;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    half4 tangentWS                : TEXCOORD3;    // xyz: tangent, w: sign
#endif

#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS) || defined(_RECEIVE_FILTERED_SPOT_SHADOWS)
    float3 casterPositionWS         : TEXCOORD4;
#endif

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half4 fogFactorAndVertexLight   : TEXCOORD5; // x: fogFactor, yzw: vertex light
#else
    half  fogFactor                 : TEXCOORD5;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord              : TEXCOORD6;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS                : TEXCOORD7;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
#ifdef DYNAMICLIGHTMAP_ON
    float2  dynamicLightmapUV : TEXCOORD9; // Dynamic lightmap UVs
#endif

#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD10;
#endif

    float4 positionCS               : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    inputData.positionWS = input.positionWS;
#endif

#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif

    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(_NORMALMAP) || defined(_DETAIL)
    float sgn = input.tangentWS.w;      // should be either +1 or -1
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);

    #if defined(_NORMALMAP)
    inputData.tangentToWorld = tangentToWorld;
    #endif
    inputData.normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
#else
    inputData.normalWS = input.normalWS;
#endif

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = viewDirWS;

#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS)
    // characters sample their caster mesh; upright weapons provide their occlusion-plane position below.
    inputData.shadowCoord = PlayerWorldToShadowCoord(input.casterPositionWS);
#elif defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
#else
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
#endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

    #if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = input.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = input.staticLightmapUV;
    #else
    inputData.vertexSH = input.vertexSH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = input.probeOcclusion;
    #endif
    #endif
}

void InitializeBakedGIData(Varyings input, inout InputData inputData)
{
    #if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
    #elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        input.positionCS.xy,
        input.probeOcclusion,
        inputData.shadowMask);
    #else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #endif
}

///////////////////////////////////////////////////////////////////////////////
//                  Vertex and Fragment functions                            //
///////////////////////////////////////////////////////////////////////////////

// Used in Standard (Physically Based) shader
Varyings LitPassVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
#if defined(_RECEIVE_PLAYER_SHADOWS) || defined(_RECEIVE_WEAPON_SHADOWS) || defined(_RECEIVE_FILTERED_SPOT_SHADOWS)
    output.casterPositionWS = vertexInput.positionWS;
#endif
    
    // modifications start here
    
    // get the sprite's x and y scale
    float2 scale = float2(
        length(TransformObjectToWorldDir(float3(1,0,0), false)),
        length(TransformObjectToWorldDir(float3(0,1,0), false))
    );
    
    // rotate the visible image about an optional grip point, independently of world geometry.
    // zero rotation/pivot reproduce the existing avatar projection.
    float3 pivotVS = TransformWorldToView(TransformObjectToWorld(float3(_SpritePivot.xy, 0)));
    float2 offsetVS = (input.positionOS.xy - _SpritePivot.xy) * scale;
    float sine, cosine;
    sincos(radians(_SpriteRotation), sine, cosine);
    offsetVS = float2(cosine * offsetVS.x - sine * offsetVS.y,
                     sine * offsetVS.x + cosine * offsetVS.y);
    float3 billboardPositionVS = pivotVS + float3(offsetVS, 0);

    float3 billboardPositionWS = TransformViewToWorld(billboardPositionVS);
    float4 billboardPositionCS = TransformWViewToHClip(billboardPositionVS);
    // modes 0/1 retain mesh/XZ depth; mode 2 can use an explicit world-space depth plane.
    float4 depthCS = vertexInput.positionCS;
    if (_SpriteFlatDepth > 0.5 && _SpriteFlatDepth < 1.5)
    {
        // project the visible vertex back onto the weapon's horizontal plane for depth.
        // otherwise a downward-rotated image can intersect the floor despite its mesh being above it.
        float3 rayWS = unity_OrthoParams.w > 0.5
            ? TransformViewToWorldDir(float3(0, 0, 1))
            : billboardPositionWS - GetCameraPositionWS();
        if (abs(rayWS.y) > 0.001)
        {
            float distance = (vertexInput.positionWS.y - billboardPositionWS.y) / rayWS.y;
            depthCS = TransformWorldToHClip(billboardPositionWS + rayWS * distance);
        }
    }
    if (_SpriteFlatDepth > 1.5)
    {
        // intersect the visible ray with a world-upright plane, facing only the camera's horizontal direction.
        // depth follows world Y rather than the camera tilt; floor exclusion belongs to the weapon render pass.
        float3 gripWS = TransformObjectToWorld(float3(_SpritePivot.xy, 0));
        float3 cameraForwardWS = TransformViewToWorldDir(float3(0, 0, 1));
        float3 planeNormal = float3(cameraForwardWS.x, 0, cameraForwardWS.z);
        float3 rayWS = unity_OrthoParams.w > 0.5 ? cameraForwardWS : billboardPositionWS - GetCameraPositionWS();
        float denominator = dot(rayWS, planeNormal);
        float3 uprightPositionWS = billboardPositionWS;
        if (abs(denominator) > 0.0001)
        {
            float distance = dot(gripWS - billboardPositionWS, planeNormal) / denominator;
            uprightPositionWS += rayWS * distance;
            depthCS = TransformWorldToHClip(uprightPositionWS);
        }
        else depthCS = billboardPositionCS;
#if defined(_RECEIVE_WEAPON_SHADOWS)
        // keep environment shadow sampling tied to the grip independently of the depth plane.
        output.casterPositionWS = uprightPositionWS;
#endif
        float planeDenominator = dot(rayWS, _SpriteDepthPlane.xyz);
        if (abs(planeDenominator) > 0.0001)
        {
            float distance = (_SpriteDepthPlane.w - dot(billboardPositionWS, _SpriteDepthPlane.xyz)) / planeDenominator;
            depthCS = TransformWorldToHClip(billboardPositionWS + rayWS * distance);
        }
    }
    billboardPositionCS.z = depthCS.z / depthCS.w * billboardPositionCS.w;
    
    // normalWS and tangentWS already normalize.
    // this is required to avoid skewing the direction during interpolation
    // also required for per-vertex lighting and SH evaluation
    //VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    //half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
    
    // replace the above lighting calculation
    // lighting should treat sprite as rotated to face the camera too. (only shadows don't)
    half3 billboardNormalWS = TransformViewToWorldDir(float3(0,0,1), true); 
    half3 vertexLight = VertexLighting(billboardPositionWS, billboardNormalWS);

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
    #endif

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);

    // replace this shit with our billboard normals
    output.normalWS = billboardNormalWS;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR) || defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    real sign = input.tangentOS.w * GetOddNegativeScale();
    //half4 tangentWS = half4(normalInput.tangentWS.xyz, sign);
    
    half3 billboardTangentWS = TransformViewToWorldDir(float3(1,0,0), true);
    half4 tangentWS = half4(billboardTangentWS, sign);
#endif
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    output.tangentWS = tangentWS;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(billboardPositionWS);
    
    //half3 viewDirWS = GetWorldSpaceNormalizeViewDir(vertexInput.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(tangentWS, output.normalWS, viewDirWS);
    output.viewDirTS = viewDirTS;
#endif

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    //OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
    OUTPUT_SH4(billboardPositionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(billboardPositionWS), output.vertexSH, output.probeOcclusion);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
#else
    output.fogFactor = fogFactor;
#endif

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    //output.positionWS = vertexInput.positionWS;
    output.positionWS = billboardPositionWS;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = billboardPositionCS;

    return output;
}

// Used in Standard (Physically Based) shader
void LitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#if defined(_PARALLAXMAP)
#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS = input.viewDirTS;
#else
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, viewDirWS);
#endif
    ApplyPerPixelDisplacement(viewDirTS, input.uv);
#endif

    // dissolve effect
    float2 dissolveUV = UNDO_TRANSFORM_TEX(input.uv, _BaseMap) + _NoiseOffset.xy;
    float dissolveNoise;
    Unity_SimpleNoise_float(dissolveUV, _NoiseScale, dissolveNoise);
    
    float dissolveThreshold = lerp(-0.001, 1.0, _DissolveAmount);
    clip(dissolveNoise - dissolveThreshold);  // discards fragment
    half ashEdge = 0.0;
    if (_BossAshProgress >= 0)
    {
        float2 ashUV = (dissolveUV - _NoiseOffset.xy) * _BossAshUV.xy + _BossAshUV.zw;
        float remaining = SAMPLE_TEXTURE2D(_BossAshMask, sampler_BossAshMask, ashUV).r - _BossAshProgress;
        clip(remaining - 0.00001);
        if (_BossAshProgress > 0 && _BossAshEdgeWidth > 0)
            ashEdge = step(remaining, _BossAshEdgeWidth * 0.55);
    }
    
    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);
    if (_DashGlow > 0.0 || _BossOvercharge.z > 0.0)
    {
        // isolate the bright cyan details from the neutral armour and dark outline.
        half cyan = min(surfaceData.albedo.g, surfaceData.albedo.b);
        half mask = smoothstep(0.08, 0.26, cyan - surfaceData.albedo.r) * smoothstep(0.25, 0.60, cyan);
        surfaceData.emission += half3(0.20, 0.85, 1.0) * ((_DashGlow + _BossOvercharge.w) * mask);
    }
    UNITY_BRANCH
    if (_BossOvercharge.z > 0.0)
    {
        // sample inside the sprite's silhouette, so the glow keeps the original coverage and depth.
        float2 stepX = float2(_BossOvercharge.x, 0);
        float2 stepY = float2(0, _BossOvercharge.y);
        half edgeAlpha = min(
            min(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepX).a,
                SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepX).a),
            min(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepY).a,
                SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepY).a));
        half rim = 1.0 - smoothstep(0.15, 0.75, edgeAlpha);
        surfaceData.emission += half3(0.06, 0.43, 1.0) * (_BossOvercharge.z * rim);
    }
    surfaceData.albedo *= _PlayerTint.rgb;

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

#ifdef FILTERED_PUNCTUAL_SHADOWS
    // sample the physical caster surface while keeping billboard position for lighting.
    filteredPunctualReceiverWS = input.casterPositionWS;
#endif
    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    
    // banding for the dissolve effect
    half visibleRegion = step(dissolveThreshold, dissolveNoise);
    half beyondEdge = step(dissolveThreshold + _EdgeWidth, dissolveNoise);
    half edgeMask = visibleRegion - beyondEdge;
    
    edgeMask *= step(0.0001, _DissolveAmount); // suppresses the edge while the enemy is not dissolving
    
    half3 dissolveEdge = _EdgeColor.rgb;
    dissolveEdge *= _EdgeBrightness;
    dissolveEdge = AdjustSaturation(dissolveEdge, _EdgeSaturation);
    
    color.rgb = lerp(color.rgb, dissolveEdge, edgeMask);
    color.rgb = lerp(color.rgb, _BossAshEdgeColor.rgb, ashEdge);
    color.rgb = lerp(color.rgb, _FlashColor.rgb, _FlashAmount);
    
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
