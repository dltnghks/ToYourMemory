Shader "ToYourMemory/UI/ParticleCameraComposite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Black Background Capture", 2D) = "black" {}
        _WhiteTex ("White Background Capture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            sampler2D _WhiteTex;
            float4 _Color;
            float4 _ClipRect;
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.localPosition = input.vertex;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                float3 black = tex2D(_MainTex, input.uv).rgb;
                float3 white = tex2D(_WhiteTex, input.uv).rgb;
                // Native alpha and additive passes both compose correctly over the UI background.
                float transmission = saturate(dot(white - black, float3(0.33333333, 0.33333333, 0.33333333)));
                float opacity = 1.0 - transmission;
                float fade = input.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                fade *= UnityGet2DClipping(input.localPosition.xy, _ClipRect);
                #endif
                return float4(black * input.color.rgb * fade, opacity * fade);
            }
            ENDCG
        }
    }
}
