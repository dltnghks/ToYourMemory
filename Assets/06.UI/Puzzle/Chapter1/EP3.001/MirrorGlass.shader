Shader "ToYourMemory/MirrorGlass"
{
    Properties
    {
        [MainTexture] _BaseMap ("Reflection", 2D) = "white" {}
        _StainMap ("Fixed Glass Markings", 2D) = "black" {}
        _StainOpacity ("Stain Opacity", Range(0, 1)) = 1
        _GlassTint ("Glass Tint", Color) = (0.55, 0.76, 0.73, 1)
        _TintStrength ("Tint Strength", Range(0, 1)) = 0.12
        _SheenColor ("Sheen Color", Color) = (0.83, 0.95, 0.91, 1)
        _SheenStrength ("Sheen Strength", Range(0, 1)) = 0.16
        _SheenShift ("Sheen Angle Movement", Range(0, 1)) = 0.3
        _EdgeStrength ("Edge Shade Strength", Range(0, 1)) = 0.18
        _EdgeWidth ("Edge Shade Width", Range(0.001, 0.15)) = 0.035
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "MirrorGlass"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_StainMap);
            SAMPLER(sampler_StainMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _GlassTint;
                half4 _SheenColor;
                float _TintStrength;
                float _SheenStrength;
                float _SheenShift;
                float _EdgeStrength;
                float _EdgeWidth;
                float _StainOpacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 reflection = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw).rgb;
                half3 color = lerp(reflection, reflection * _GlassTint.rgb, _TintStrength);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                float3 normal = normalize(TransformObjectToWorldDir(float3(0, 0, -1)));
                float angle = dot(view, right);
                float grazing = 1 - saturate(abs(dot(view, normal)));
                // Surface-space bands move with viewing angle, not with the reflected image.
                float stripe = input.uv.x - input.uv.y * 0.38 + angle * _SheenShift;
                float broad = 1 - smoothstep(0.055, 0.075, abs(stripe - 0.24));
                float thin = 1 - smoothstep(0.014, 0.026, abs(stripe - 0.49));
                float sheen = saturate((broad + thin * 0.65) * _SheenStrength * (1 + grazing));
                color = lerp(color, _SheenColor.rgb, sheen);
                float2 edge = min(input.uv, 1 - input.uv);
                // Match the octagonal opening's beveled corners.
                float diagonal = (edge.x / 0.09 + edge.y / 0.165 - 1) * 0.079;
                float distanceToEdge = min(min(edge.x, edge.y), diagonal);
                float border = 1 - smoothstep(0, _EdgeWidth, distanceToEdge);
                color *= 1 - border * _EdgeStrength;
                // Map glass UVs into the original illustration's glass rectangle.
                float2 stainUV = input.uv * float2(0.746, 0.529) + float2(0.128, 0.238);
                half4 stain = SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, stainUV);
                color = lerp(color, stain.rgb, stain.a * _StainOpacity);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
