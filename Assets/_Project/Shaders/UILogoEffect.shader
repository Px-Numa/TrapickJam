// タイトルロゴ用のUIエフェクトシェーダー。
// uGUI の Image はマテリアルを1つしか持てないため、
// 「シャイン（斜めの光帯がロゴ表面を走る）」と「グロー（輪郭の外側が発光する）」を
// 1本のシェーダーに統合している。
// UI/Default 相当の描画（矩形クリップ・ステンシル対応）を土台にしているため、
// _ShineIntensity と _GlowIntensity を 0 にすれば通常のUI表示と同じ見た目になる。
//
// グローはテクスチャのアルファを周囲8方向へサンプリングして輪郭を検出する方式のため、
// 元画像の外周に透明の余白が必要になる。余白が足りない辺では発光が途切れる。
Shader "TrapCollector/UILogoEffect"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        // --- シャイン（光帯） ---
        // 光帯の色。HDR指定で1を超える値を入れると強く光る。
        [HDR] _ShineColor ("Shine Color", Color) = (1,1,1,1)
        // 光帯の現在位置。0でロゴ左端、1で右端に相当し、スクリプトから外側→外側へ動かす。
        _ShineProgress ("Shine Progress", Range(-1,2)) = -1
        // 光帯の太さ（UV比）。大きいほどぼんやり広がる。
        _ShineWidth ("Shine Width", Range(0.01,1)) = 0.15
        // 光帯の傾き（度）。0で垂直、正の値で右上がりに傾く。
        _ShineAngle ("Shine Angle", Range(-89,89)) = 30
        // 光帯の強さ。0で無効。
        _ShineIntensity ("Shine Intensity", Range(0,3)) = 1

        // --- グロー（輪郭の発光） ---
        [HDR] _GlowColor ("Glow Color", Color) = (1,0.9,0.5,1)
        // 輪郭を探す距離（テクセル単位）。大きいほど太く滲む。
        _GlowWidth ("Glow Width", Range(0,16)) = 4
        // 発光の強さ。0で無効。
        _GlowIntensity ("Glow Intensity", Range(0,3)) = 1

        // 以下は UI/Default と同じマスク・ステンシル対応用プロパティ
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
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            fixed4 _ShineColor;
            float _ShineProgress;
            float _ShineWidth;
            float _ShineAngle;
            float _ShineIntensity;

            fixed4 _GlowColor;
            float _GlowWidth;
            float _GlowIntensity;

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

            // 指定した半径で周囲8方向のアルファを拾い、最も濃いものを返す。
            // 元画像が不透明な位置の近傍ほど大きな値になるため、輪郭の検出に使える。
            half SampleAlphaRing(float2 uv, float2 radius)
            {
                half a = 0;
                a = max(a, tex2D(_MainTex, uv + float2( radius.x, 0)).a);
                a = max(a, tex2D(_MainTex, uv + float2(-radius.x, 0)).a);
                a = max(a, tex2D(_MainTex, uv + float2(0,  radius.y)).a);
                a = max(a, tex2D(_MainTex, uv + float2(0, -radius.y)).a);
                a = max(a, tex2D(_MainTex, uv + float2( radius.x,  radius.y)).a);
                a = max(a, tex2D(_MainTex, uv + float2(-radius.x,  radius.y)).a);
                a = max(a, tex2D(_MainTex, uv + float2( radius.x, -radius.y)).a);
                a = max(a, tex2D(_MainTex, uv + float2(-radius.x, -radius.y)).a);
                return a;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 source = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                // --- グロー：輪郭の外側だけを発光させる ---
                // 近い輪と遠い輪の2段でサンプリングし、遠いほど弱くすることで外側へ減衰させる。
                float2 glowRadius = _MainTex_TexelSize.xy * _GlowWidth;
                half ringNear = SampleAlphaRing(IN.texcoord, glowRadius * 0.5);
                half ringFar  = SampleAlphaRing(IN.texcoord, glowRadius);
                half ringAlpha = max(ringNear, ringFar * 0.5);
                // 元画像が描かれている部分は除外し、外側のみを残す。
                half glowAlpha = saturate(ringAlpha - source.a) * _GlowIntensity;

                half4 glow = _GlowColor;
                glow.a *= saturate(glowAlpha) * IN.color.a;

                // 元画像が不透明な場所は元の色を、透明な場所はグローを出す。
                half4 color = lerp(glow, source, source.a);

                // --- シャイン：ロゴの内側にだけ光帯を加算する ---
                float angleRad = radians(_ShineAngle);
                float2 shineDir = float2(cos(angleRad), sin(angleRad));
                // UV中心を原点として射影し、おおよそ 0〜1 の範囲に収まる位置を求める。
                float projected = dot(IN.texcoord - 0.5, shineDir) + 0.5;
                float distanceToBand = abs(projected - _ShineProgress);
                // 帯の中心ほど明るく、_ShineWidth の外側では 0 になる。
                half shine = 1 - smoothstep(0, _ShineWidth, distanceToBand);
                color.rgb += _ShineColor.rgb * shine * _ShineIntensity * source.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
        ENDCG
        }
    }
}
