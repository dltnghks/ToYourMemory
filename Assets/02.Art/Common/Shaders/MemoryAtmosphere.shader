Shader "ToYourMemory/Examples/Memory Atmosphere"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Strength ("Effect Strength", Range(0, 1)) = 0.85
        _Warmth ("Warmth", Range(0, 1)) = 0.75
        _Glow ("Soft Highlight Glow", Range(0, 1)) = 0.45
        _Vignette ("Vignette", Range(0, 1)) = 0.12
        [Toggle] _Compare ("Compare With Original", Float) = 0
        _Split ("Comparison Divider", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Warm Memory"
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half _Strength;
                half _Warmth;
                half _Glow;
                half _Vignette;
                half _Compare;
                float _Split;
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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half3 ToDisplayColor(half3 color)
            {
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    return LinearToSRGB(max(color, 0));
                #else
                    return max(color, 0);
                #endif
            }

            half3 Highlight(float2 uv)
            {
                half3 color = ToDisplayColor(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb);
                half luminance = dot(color, half3(0.2126, 0.7152, 0.0722));
                return color * smoothstep(0.6h, 1.0h, luminance);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half4 original = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                bool originalSide = _Compare > 0.5h && uv.x < _Split;
                half3 result = original.rgb;
                if (!originalSide && _Strength > 0.0001h)
                {
                    half3 color = ToDisplayColor(original.rgb);
                    half luminance = dot(color, half3(0.2126, 0.7152, 0.0722));
                    half highlights = smoothstep(0.08h, 0.85h, luminance);
                    half3 tint = lerp(half3(1.06, 1.025, 0.97), half3(1.14, 1.035, 0.86), highlights);
                    half3 memory = color * lerp(half3(1, 1, 1), tint, _Warmth);
                    memory = lerp(dot(memory, half3(0.2126, 0.7152, 0.0722)).xxx, memory, 0.94h);
                    memory = (memory - 0.35h) * 0.92h + 0.35h;
                    memory += half3(0.008, 0.005, 0.001) * _Warmth;

                    // A small fixed kernel spreads bright regions without blurring puzzle details.
                    float2 radius = abs(_MainTex_TexelSize.xy) * 5.0;
                    half3 glow = Highlight(uv) * 4.0h;
                    [unroll]
                    for (int y = -1; y <= 1; y++)
                    {
                        [unroll]
                        for (int x = -1; x <= 1; x++)
                        {
                            if (x != 0 || y != 0)
                            {
                                glow += Highlight(uv + float2(x, y) * radius);
                            }
                        }
                    }
                    memory += glow * (_Glow / 12.0h) * half3(0.16, 0.13, 0.09);
                    float2 centered = (uv - 0.5) * 2.0;
                    memory *= 1.0h - smoothstep(0.25, 1.4, dot(centered, centered)) * _Vignette;
                    half3 displayColor = lerp(color, saturate(memory), _Strength);
                    #if !defined(UNITY_COLORSPACE_GAMMA)
                        result = SRGBToLinear(displayColor);
                    #else
                        result = displayColor;
                    #endif
                }
                if (_Compare > 0.5h && abs(uv.x - _Split) < abs(_MainTex_TexelSize.x))
                {
                    result = half3(0.8, 0.65, 0.4);
                }
                return half4(result, original.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
