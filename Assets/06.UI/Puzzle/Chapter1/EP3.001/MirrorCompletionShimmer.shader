Shader "UI/MirrorCompletionShimmer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MarkRect ("Mark UV Rect (min XY, max ZW)", Vector) = (0.58,0.36,0.68,0.51)
        _MarkColor ("Mark Color", Color) = (0.204,0.267,0.255,1)
        _ColorTolerance ("Color Tolerance", Range(0.001,0.5)) = 0.12
        _ElapsedTime ("Elapsed Time", Float) = 0
        _Intensity ("Intensity", Range(0,1)) = 0
        _LineMappingX ("Line Mapping X", Vector) = (1,0,0,0)
        _LineMappingY ("Line Mapping Y", Vector) = (0,1,0,0)
        _DotMappingX ("Dot Mapping X", Vector) = (1,0,0,0)
        _DotMappingY ("Dot Mapping Y", Vector) = (0,1,0,0)
        _LineVisible ("Line Visible", Float) = 1
        _DotVisible ("Dot Visible", Float) = 1
        _MarkingEnabled ("Marking Enabled", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "MirrorMarkings.hlsl"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MarkRect;
            fixed4 _MarkColor;
            float _ColorTolerance;
            float _ElapsedTime;
            float _Intensity;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float sparkle(float2 p, float2 center, float phase)
            {
                float2 d = abs(p - center);
                float vertical = saturate(1.0 - d.x / 0.025) * saturate(1.0 - d.y / 0.13);
                float horizontal = saturate(1.0 - d.y / 0.025) * saturate(1.0 - d.x / 0.13);
                float twinkle = pow(saturate(sin(_ElapsedTime * 4.0 + phase)), 5.0);
                return max(vertical, horizontal) * twinkle;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 source = tex2D(_MainTex, i.texcoord) + _TextureSampleAdd;
                float2 inside = step(_MarkRect.xy, i.texcoord) * step(i.texcoord, _MarkRect.zw);
                float distanceToMark = length(source.rgb - _MarkColor.rgb);
                float tolerance = max(_ColorTolerance, 0.001);
                float mark = 1.0 - smoothstep(tolerance * 0.5, tolerance, distanceToMark);
                float2 local = (i.texcoord - _MarkRect.xy) / max(_MarkRect.zw - _MarkRect.xy, float2(0.0001, 0.0001));
                float coverage = inside.x * inside.y * mark;
                if (_MarkingEnabled > 0.5)
                {
                    float3 lineDelta, dotDelta;
                    float lineInside, dotInside;
                    float2 lineSource, dotSource;
                    MirrorMarkSamples(_MainTex, i.texcoord, lineDelta, dotDelta, lineInside, dotInside, lineSource, dotSource);
                    float lineWeight = saturate(length(lineDelta) * 20.0) * lineInside;
                    float dotWeight = saturate(length(dotDelta) * 20.0) * dotInside;
                    coverage = saturate(lineWeight + dotWeight);
                    float2 original = lineWeight >= dotWeight ? lineSource : dotSource;
                    local = (original / float2(1050.0, 730.0) - _MarkRect.xy) / max(_MarkRect.zw - _MarkRect.xy, float2(0.0001, 0.0001));
                }
                float wave = local.x + local.y * 0.55 - _ElapsedTime * 0.65;
                float3 rainbow = 0.58 + 0.42 * cos(6.28318 * (wave + float3(0.0, 0.33, 0.67)));
                float sweep = pow(saturate(1.0 - abs(frac(wave * 0.55) - 0.5) * 8.0), 2.0);
                float stars = sparkle(local, float2(0.27, 0.8), 0.0)
                    + sparkle(local, float2(0.67, 0.28), 2.1)
                    + sparkle(local, float2(0.59, 0.30), 4.2)
                    + sparkle(local, float2(0.75, 0.30), 5.3);
                fixed4 color;
                color.rgb = lerp(rainbow, float3(1,1,1), saturate(sweep * 0.6 + stars)) * i.color.rgb;
                color.a = source.a * coverage * saturate(_Intensity) * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
