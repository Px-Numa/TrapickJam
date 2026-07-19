// トラップ設置プレビュー（ゴースト）専用の半透明ホログラム風シェーダー。
// TrapGhostPreview.cs がトラップ本体のマテリアルをこのシェーダーのマテリアルへ
// 総取り替えし、元のテクスチャ（_BaseMap）と色（_BaseColor）だけを引き継ぐ。
// 元のシェーダーが何であっても（自作 Shader Graph・トゥーン等）確実に半透明表示できる。
//
// 構成（単一パス）:
//   GhostColor : テクスチャ×色の半透明描画＋フレネル（リム発光）。縁がほんのり光るホログラム調。
//
// ※ 以前は「深度プライム（色なし）→ カラー」の2パス構成だったが、URP の Forward レンダラーは
//    同一 LightMode（タグ無し＝暗黙の SRPDefaultUnlit）のパスを複数並べた場合、
//    最初に一致した1パスしか描画しない。そのため色を出す2パス目がスキップされ、
//    深度のみ書き込む1パス目だけが走ってプレビューが「完全に透明」になる不具合があった。
//    これを避けるため単一パスへ集約し、LightMode を明示したうえで
//    背面カリング（Cull Back）により自己重なり面の透明度ムラを実用十分に抑える方式へ変更した。
Shader "TrapCollector/TrapGhostPreview"
{
    Properties
    {
        // 元マテリアルから引き継ぐメインテクスチャ
        _BaseMap ("Base Map", 2D) = "white" {}
        // 元マテリアルの色×ティント。αが全体の不透明度になる
        _BaseColor ("Base Color", Color) = (1, 1, 1, 0.4)
        // リム発光の色。設置可否で TrapGhostPreview.cs が切り替える
        _RimColor ("Rim Color", Color) = (0.6, 0.85, 1, 1)
        // リム発光の鋭さ。大きいほど縁の細い範囲だけが光る
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        // 形状に依存しない全体発光の強さ。平らなトラップでも均一に光らせるための係数
        _GlowStrength ("Glow Strength", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // ---- ゴースト本体（半透明テクスチャ＋リム発光）。単一パス構成 ----
        Pass
        {
            Name "GhostColor"
            // URP の透明描画パスに確実に拾わせるため LightMode を明示する。
            // （タグ無しだと暗黙の SRPDefaultUnlit 扱いになり、複数パス時に描画されない問題があった）
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            // 半透明のため深度は書き込まない。背面カリングで前面だけを描き、透明度を均一に保つ。
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // SRP Batcher 対応のため UnityPerMaterial CBUFFER でマテリアルプロパティを宣言する
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _GlowStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = positionInputs.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(positionInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 元マテリアルから引き継いだテクスチャ×色（RGB はティント）。
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 rgb = baseTex.rgb * _BaseColor.rgb;

                // フレネル: 視線と法線のなす角が大きい（＝モデルの縁）ほど強く発光する。
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDirWS = normalize(IN.viewDirWS);
                half rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);

                // リムは加算で乗せ、縁がほんのり光るホログラム調にする（立体トラップ向け）。
                rgb += _RimColor.rgb * rim;

                // 形状に依存しない全体発光。フレネルが効かない平らなトラップ（矢印など）でも
                // 均一に光らせ、ホログラムらしさを出す。色はリム色を流用（可:青白/不可:赤）。
                rgb += _RimColor.rgb * _GlowStrength;

                // 不透明度の基本は _BaseColor.a（全体の不透明度）とし、
                // 縁のリム分と全体発光分だけアルファを持ち上げ、発光部分の視認性を上げる。
                // さらに元テクスチャのアルファを乗算し、アルファに柄を持つテクスチャ
                // （クロスボウの中心線点線など）の抜き部分をプレビューでも透明にする。
                // 通常のトラップビジュアルはアルファ=1のため、この乗算で見た目は変わらない。
                half alpha = saturate(_BaseColor.a + (rim + _GlowStrength) * _RimColor.a) * baseTex.a;

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
