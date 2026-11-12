Shader "ToYourMemory/Interaction/Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _InteractionGlowBlurDirection;
        float4 _InteractionGlowBlurSettings;

        half4 SampleGlowSource(float2 uv, bool premultiply)
        {
            half4 sample = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
            if (premultiply)
            {
                sample.rgb *= sample.a;
            }
            return sample;
        }

        half4 BlurGlow(float2 uv, bool premultiply)
        {
            float2 direction = _InteractionGlowBlurDirection.xy;
            half4 color = SampleGlowSource(uv, premultiply);
            float totalWeight = 1;
            float weight = 1;
            float ratio = _InteractionGlowBlurSettings.y;
            int sampleCount = (int)_InteractionGlowBlurSettings.x;
            [loop]
            for (int tap = 1; tap <= sampleCount; tap++)
            {
                weight *= ratio;
                ratio *= _InteractionGlowBlurSettings.z;
                color += (SampleGlowSource(uv + direction * tap, premultiply) + SampleGlowSource(uv - direction * tap, premultiply)) * weight;
                totalWeight += 2 * weight;
            }
            return color / totalWeight;
        }
        ENDHLSL

        Pass
        {
            Name "Interaction Outline"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D_X(_InteractionHighlightMask);
            TEXTURE2D_X(_InteractionGlowMask);
            float4 _InteractionHighlightMask_TexelSize;
            float4 _InteractionOutlineSettings;
            float4 _InteractionGlowSettings;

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
                half3 glow = 0;
                UNITY_BRANCH
                if (_InteractionGlowSettings.y > 0)
                {
                    // The blurred mask stores premultiplied color, so zero-strength highlights cannot glow.
                    glow = SAMPLE_TEXTURE2D_X(_InteractionGlowMask, sampler_LinearClamp, uv).rgb;
                    glow *= _InteractionGlowSettings.y * _InteractionOutlineSettings.y * outside * (1 - outline);
                }
                return half4(color * outline + glow, outline);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Interaction Glow Horizontal Blur"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragHorizontal

            half4 FragHorizontal(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return BlurGlow(input.texcoord, true);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Interaction Glow Vertical Blur"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragVertical

            half4 FragVertical(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return BlurGlow(input.texcoord, false);
            }
            ENDHLSL
        }
    }
}
