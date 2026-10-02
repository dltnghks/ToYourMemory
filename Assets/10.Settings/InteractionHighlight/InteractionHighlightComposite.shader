Shader "ToYourMemory/Interaction/Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Interaction Outline"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_InteractionHighlightMask);
            float4 _InteractionHighlightMask_TexelSize;
            float4 _InteractionOutlineSettings;

            static const float2 Directions[8] =
            {
                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                float2(0.7071, 0.7071), float2(-0.7071, 0.7071),
                float2(0.7071, -0.7071), float2(-0.7071, -0.7071)
            };

            half4 SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_InteractionHighlightMask, sampler_LinearClamp, uv);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 center = SampleMask(uv);
                half4 nearest = center;
                float2 texel = _InteractionHighlightMask_TexelSize.xy;

                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    half4 nearMask = SampleMask(uv + Directions[i] * texel * _InteractionOutlineSettings.x);
                    if (nearMask.a > nearest.a)
                    {
                        nearest = nearMask;
                    }
                }

                half outside = 1 - saturate(center.a * 100);
                half outline = saturate((nearest.a - center.a) * 2) * outside;
                half3 color = saturate(nearest.rgb * _InteractionOutlineSettings.y);
                return half4(color, outline);
            }
            ENDHLSL
        }
    }
}
