// 設置トラップ専用のアウトライン（法線押し出し／Inverted Hull）シェーダー。
//
// 【使い方】
// このシェーダーのマテリアル（M_TrapOutline）を PC_Renderer の Render Objects の
// Override Material に指定し、Pass Index で 0/1/2 を使い分ける。
// Renderer 自身のマテリアルとして割り当てる用途では使わない。
// 【重要】3つのフィーチャーはこの順番で実行する必要がある（0 が 2 の前提を作るため）。
//   Pass 0 BodyStencilMask   … 本体の画面上の領域をステンシルへ記録（色は書かない）
//   Pass 1 OutlineVisible    … 遮蔽されていない部分の輪郭
//   Pass 2 OutlineOccluded   … 壁の裏に隠れている部分の輪郭
//
// 【なぜステンシルのマスクが要るのか】
// 遮蔽用パスは ZTest Greater で描くが、膨張ハルの裏面はトラップ本体そのものより
// 奥にあるため、何もしないと「シルエット全体」が深度テストを通過して塗りつぶされる。
// 実際に実装して確認したところ、トラップが単色のベタ塗りになった。
// そこで本体の領域を先にステンシルへ記録し、遮蔽用パスをその外側だけに限定して
// 「輪郭だけが壁の裏から透けて見える」状態にしている。
//
// 【なぜ背面描画なのか】
// メッシュを法線方向へ少し膨らませて「裏面だけ」描くと、本体からはみ出した部分だけが
// 縁取りとして残る。本体そのものは通常のパスで手前に描かれるため上書きされる。
// フルスクリーンのエッジ検出より軽く、レイヤーマスクで対象を完全に絞れる。
//
// 【押し出し方向の2モード】
// 箱型・板型のメッシュは辺で法線が分割されている（ハードエッジ）ことが多く、
// 法線方向へ押し出すと角で面が繋がらず輪郭が分断されて見える。
// そのため押し出し方向を2通り用意し、マテリアルのチェックボックスで比較できるようにしている。
// ・既定（キーワードOFF）… 頂点法線方向。凹凸のあるメッシュで形に忠実
// ・_OUTLINE_FROM_BOUNDS_CENTER … Renderer のバウンディングボックス中心から外向き。
//   角で必ず連続するため箱型で破綻しない。細長い形状では太さが不均一になる。
//   ピボット位置に依存しないよう、メッシュ原点ではなくバウンズ中心を使う。
Shader "TrapCollector/TrapOutline"
{
    Properties
    {
        // 実行時は TrapOutlineApplier が MaterialPropertyBlock で
        // トラップのカテゴリ（Finish／Move）に応じた色を Renderer ごとに流し込む。
        // ここの値はプレビュー用の既定値。
        [HDR] _OutlineColor ("Outline Color", Color) = (1, 1, 1, 1)
        [HDR] _OutlineColorOccluded ("Outline Color (Occluded)", Color) = (1, 1, 1, 0.5)
        // ワールド空間での太さ（メートル）。Transform のスケールに影響されない。
        // 0 にすると線が消えるため、個別 Renderer の除外にも使う。
        _OutlineWidth ("Outline Width (m)", Range(0, 0.2)) = 0.02
        [Toggle(_OUTLINE_FROM_BOUNDS_CENTER)] _UseBoundsCenter ("Extrude From Bounds Center", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // 頂点処理とプロパティは3パスで共通なので HLSLINCLUDE にまとめる。
        // 差分は Cull / ZTest / Stencil と、使う頂点関数・参照する色プロパティだけ。
        // #pragma は使う関数がパスごとに違うため、各パス側に置く。
        HLSLINCLUDE
        #pragma shader_feature_local_vertex _OUTLINE_FROM_BOUNDS_CENTER

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            half4 _OutlineColorOccluded;
            float _OutlineWidth;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionHCS : SV_POSITION;
        };

        // Pass 0 専用。膨張させず、本体そのものの形をステンシルへ記録するために使う。
        Varyings vertBody(Attributes input)
        {
            Varyings output;
            output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
            return output;
        }

        Varyings vert(Attributes input)
        {
            Varyings output;

            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

        #ifdef _OUTLINE_FROM_BOUNDS_CENTER
            // Renderer のワールド空間バウンディングボックス（UnityPerDraw で供給される）の
            // 中心から外向きに押し出す。頂点法線を使わないのでハードエッジでも輪郭が途切れない。
            float3 boundsCenterWS = (unity_RendererBounds_Min.xyz + unity_RendererBounds_Max.xyz) * 0.5;
            float3 offsetWS = positionWS - boundsCenterWS;
            // 頂点が中心と一致する退化ケースで normalize が NaN になるのを避ける。
            float offsetLength = max(length(offsetWS), 1e-5);
            float3 extrudeDirWS = offsetWS / offsetLength;
        #else
            // 通常の法線押し出し。非一様スケールでも向きが崩れないよう
            // TransformObjectToWorldNormal（逆転置行列）を使う。
            float3 extrudeDirWS = normalize(TransformObjectToWorldNormal(input.normalOS));
        #endif

            positionWS += extrudeDirWS * _OutlineWidth;
            output.positionHCS = TransformWorldToHClip(positionWS);
            return output;
        }
        ENDHLSL

        Pass
        {
            // Pass Index 0 … 本体の画面上の領域をステンシルへ記録するだけのパス。
            // 色も深度も書かない（ColorMask 0 / ZWrite Off）。
            // ZTest Always にしているのは、トラップが壁の裏にあるときも領域を記録する必要があるため。
            // ここで記録しないと Pass 2 が本体の内側まで塗りつぶす。
            //
            // ステンシルは他機能と衝突しないよう bit4（値 16）だけを読み書きする。
            Name "BodyStencilMask"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Back
            ZWrite Off
            ZTest Always
            ColorMask 0

            Stencil
            {
                Ref 16
                ReadMask 16
                WriteMask 16
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vertBody
            #pragma fragment frag

            half4 frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            // Pass Index 1 … 遮蔽されていない部分の輪郭。
            //
            // 不透明なトラップなら、膨張ハルの裏面が本体より奥にあるため
            // ZTest LEqual だけで本体の内側が落ち、はみ出した縁だけが残る。
            // ただし設置プレビュー（ゴースト）は ZWrite Off で深度を書かないため、
            // 深度だけに頼るとシルエット全体が塗りつぶされてしまう。
            // そのため Pass 0 のステンシルマスクをここでも参照し、
            // 深度を書かない対象でも「縁だけ」になるようにしている。
            Name "OutlineVisible"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 16
                ReadMask 16
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag(Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        Pass
        {
            // Pass Index 2 … 壁や柱の裏に隠れている部分の輪郭。
            // ZTest Greater で「手前に遮蔽物があるときだけ」描き、
            // さらに Pass 0 が記録した本体領域の外側（Comp NotEqual）に限定する。
            // この2条件の組み合わせで「塗りつぶしではなく輪郭だけが透けて見える」状態になる。
            Name "OutlineOccluded"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest Greater
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 16
                ReadMask 16
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag(Varyings input) : SV_Target
            {
                return _OutlineColorOccluded;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
