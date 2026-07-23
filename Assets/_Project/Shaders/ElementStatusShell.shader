// 属性状態の「膜」を敵に重ねて表示するための半透明シェル用シェーダー（URP / Unlit）。
// EnemyElementStatusOverlay が敵メッシュを複製したレンダラーへこのマテリアルを割り当て、
// MaterialPropertyBlock で _Color（RGBA）を書き換えて点滅させる。
//
// ・_Inflate で頂点を法線方向へわずかに押し出し、元メッシュとの Z ファイティングを避ける
//   （スキンメッシュは Transform スケールで膨らませられないため、頂点押し出しで対応する）。
// ・フレネルで縁を強めに光らせ、属性エネルギーをまとったような見た目にする。
Shader "TrapCollector/ElementStatusShell"
{
    Properties
    {
        // 膜の色。アルファが膜の濃さ。実行時は MaterialPropertyBlock で上書きして点滅させる
        _Color ("Color", Color) = (1, 0.6, 0.1, 0.5)
        // 頂点を法線方向へ押し出す量（ワールド単位・メートル）。Z ファイティング回避用の薄皮。
        // ワールド空間で加算するため、モデルの Transform スケールに依存しない。
        _Inflate ("Inflate (world m)", Range(0, 0.2)) = 0.03
        // フレネル（縁光り）の鋭さ
        _RimPower ("Rim Power", Range(0.5, 8)) = 2
        // 縁光りの強さ
        _RimStrength ("Rim Strength", Range(0, 3)) = 1.2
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

        Pass
        {
            Name "ShellColor"
            // URP の透明描画パスに確実に拾わせるため LightMode を明示する。
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // SRP Batcher 対応のため UnityPerMaterial CBUFFER で宣言する。
            // （MaterialPropertyBlock による _Color 上書きも機能する）
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Inflate;
                half _RimPower;
                half _RimStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // ワールド空間で法線方向へ押し出す。
                // オブジェクト空間で押し出すとモデルの Transform スケール（例: 100 倍）が乗って
                // 膜が巨大に膨らんでしまうため、必ずワールド空間で一定量だけ外側へ出す。
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 positionWS = positionInputs.positionWS + normalWS * _Inflate;
                OUT.positionHCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = normalWS;
                OUT.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDirWS = normalize(IN.viewDirWS);

                // フレネル: 縁ほど強く光らせる。
                half rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);

                half3 rgb = _Color.rgb * (1.0 + rim * _RimStrength);
                // 縁ではアルファも持ち上げ、輪郭を強調する。
                half alpha = saturate(_Color.a + rim * _RimStrength * _Color.a);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
