// 画面全体を覆う暗幕とビネット（周辺減光）を兼ねるUIシェーダー。
// テクスチャを使わずUV中心からの距離だけで濃さを決めるため、素材画像を用意する必要がない。
//
// 中央の濃さ(_CenterAlpha)と四隅の濃さ(_EdgeAlpha)を別々に指定できるので、
// 「全体を均一に暗くする暗幕」と「周辺だけ暗くするビネット」を1枚のImageで賄える。
// _CenterAlpha と _EdgeAlpha を同じ値にすれば単純な暗幕、
// _CenterAlpha を 0 にすれば純粋なビネットになる。
//
// 距離は矩形のUVそのままで測るため、横長の画面では減光の形も横長の楕円になる。
// 画面の形に沿うためビネットとしてはこのほうが自然であり、意図的に縦横比の補正はしていない。
Shader "TrapCollector/UIVignette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        // 覆う色。黒以外にすれば色被せの演出にも使える。
        _OverlayColor ("Overlay Color", Color) = (0,0,0,1)
        // 画面中央の濃さ。暗幕としての基礎的な暗さになる。
        _CenterAlpha ("Center Alpha", Range(0,1)) = 0.25
        // 画面四隅の濃さ。ビネットの強さになる。
        _EdgeAlpha ("Edge Alpha", Range(0,1)) = 0.75
        // 中央からこの距離までは _CenterAlpha のまま。0で中心、1で四隅。
        _Radius ("Radius", Range(0,1)) = 0.55
        // _Radius から外側へ向かって濃くなるまでの幅。大きいほど柔らかい。
        _Softness ("Softness", Range(0.01,1)) = 0.45

        // 以下は UI/Default と同じマスク・ステンシル対応用プロパティ
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord  : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _ClipRect;

            fixed4 _OverlayColor;
            float _CenterAlpha;
            float _EdgeAlpha;
            float _Radius;
            float _Softness;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // UV中心を原点とした -1〜1 の座標に直し、四隅がちょうど 1 になるよう正規化する。
                float2 centered = (IN.texcoord - 0.5) * 2;
                float distanceFromCenter = length(centered) * 0.70710678; // 1/sqrt(2)

                // _Radius から _Radius + _Softness にかけて、中央の濃さから四隅の濃さへ移る。
                float t = smoothstep(_Radius, _Radius + _Softness, distanceFromCenter);
                float alpha = lerp(_CenterAlpha, _EdgeAlpha, t);

                half4 color = _OverlayColor;
                // Image側のcolorで全体の濃さと表示/非表示をまとめて調整できるようにする。
                color.a *= alpha * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                return color;
            }
        ENDCG
        }
    }
}
