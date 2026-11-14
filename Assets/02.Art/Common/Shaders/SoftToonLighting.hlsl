#ifndef TOYOURMEMORY_SOFT_TOON_LIGHTING_INCLUDED
#define TOYOURMEMORY_SOFT_TOON_LIGHTING_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float3 MemoryAdditionalToonLight(Light light, float3 normalWS, float3 viewDirection,
    float darkBoundary, float lightBoundary, float softness, float midLevel, float specularStrength)
{
    float ndl = saturate(dot(normalWS, light.direction));
    float mid = smoothstep(darkBoundary - softness, darkBoundary + softness, ndl);
    float bright = smoothstep(lightBoundary - softness, lightBoundary + softness, ndl);
    float diffuse = mid * midLevel + bright * (1.0 - midLevel);
    float3 halfway = SafeNormalize(light.direction + viewDirection);
    float highlight = smoothstep(0.965, 0.985, saturate(dot(normalWS, halfway))) * mid * specularStrength;
    return light.color * (diffuse + highlight) * light.distanceAttenuation * light.shadowAttenuation;
}
#endif

// Main-light bands, texture composition and ambient tint are editable graph nodes.
// Additional lights need the same band calculation once per light inside URP's light loop.
void MemoryToonLighting_float(float3 PositionWS, float3 NormalWS, float3 ViewDirectionWS, float2 ScreenUV,
    float DarkBoundary, float LightBoundary, float Softness, float MidLevel, float SpecularStrength,
    out float3 MainDirection, out float3 MainRadiance, out float3 AdditionalToon,
    out float3 AmbientSH, out float MainSpecular)
{
    float3 normalWS = normalize(NormalWS);
    float3 viewDirection = normalize(ViewDirectionWS);
    AdditionalToon = 0;
    #if defined(SHADERGRAPH_PREVIEW)
        MainDirection = normalize(float3(0.4, 0.6, 0.7));
        MainRadiance = float3(1, 0.95, 0.9);
        AmbientSH = float3(0.15, 0.15, 0.15);
        MainSpecular = 0;
    #else
        InputData inputData = (InputData)0;
        inputData.positionWS = PositionWS;
        inputData.normalWS = normalWS;
        inputData.normalizedScreenSpaceUV = ScreenUV;
        #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
            inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(PositionWS));
        #else
            inputData.shadowCoord = TransformWorldToShadowCoord(PositionWS);
        #endif
        half4 shadowMask = half4(1, 1, 1, 1);
        // Apply SSAO to lighting here so emission and transparent camera fades stay unaffected.
        AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ScreenUV);
        Light mainLight = GetMainLight(inputData.shadowCoord, PositionWS, shadowMask);
        MainDirection = mainLight.direction;
        MainRadiance = mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation * aoFactor.directAmbientOcclusion;
        float3 halfway = SafeNormalize(mainLight.direction + viewDirection);
        MainSpecular = smoothstep(0.965, 0.985, saturate(dot(normalWS, halfway))) * SpecularStrength;
        AmbientSH = max(SampleSH(normalWS), 0) * aoFactor.indirectAmbientOcclusion;
        #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
            #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                    AdditionalToon += MemoryAdditionalToonLight(light, normalWS, viewDirection,
                        DarkBoundary, LightBoundary, Softness, MidLevel, SpecularStrength);
                }
            #endif
            uint count = GetAdditionalLightsCount();
            LIGHT_LOOP_BEGIN(count)
                Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                AdditionalToon += MemoryAdditionalToonLight(light, normalWS, viewDirection,
                    DarkBoundary, LightBoundary, Softness, MidLevel, SpecularStrength);
            LIGHT_LOOP_END
        #endif
    #endif
}

#endif
