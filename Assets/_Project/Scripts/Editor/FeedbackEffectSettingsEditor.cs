using UnityEditor;
using UnityEngine;

/// <summary>
/// <see cref="FeedbackEffectSettings"/> の Inspector を日本語で表示するエディタ拡張。
///
/// 既定の表示は英語のフィールド名（Scale Multiplier など）になり、
/// 「どれを触ればヒットエフェクトがどう変わるのか」が読み取りづらいため、
/// ラベルと説明を日本語で描き直している。設定値そのものの扱いは変えていない。
/// </summary>
[CustomEditor(typeof(FeedbackEffectSettings))]
public class FeedbackEffectSettingsEditor : Editor
{
    private static readonly GUIContent ScaleLabel = new GUIContent(
        "大きさ（倍）",
        "ヒットエフェクト全体の拡大率。1 で元のまま、4 なら4倍の大きさになる。");

    private static readonly GUIContent OpacityLabel = new GUIContent(
        "不透明度（濃さ）",
        "パーティクルの透明度を不透明側へ寄せる倍率。1 で元のまま。"
        + "元から不透明なパーツには効かないため、薄さが直らない場合は下の2つを調整する。");

    private static readonly GUIContent BrightnessLabel = new GUIContent(
        "明るさ",
        "パーティクルの色の明るさの倍率。加算合成のパーツ（閃光・火花）は"
        + "「明るさ＝濃さ」なので、明るい床の上で飛んで見える場合はここを上げる。");

    private static readonly GUIContent LifetimeLabel = new GUIContent(
        "表示時間（倍）",
        "エフェクトが消えるまでの長さの倍率。元が 0.15〜0.8 秒と短いため、"
        + "「一瞬すぎて見えない」場合はここを上げるのが最も効く。");

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.HelpBox(
            "トラップのヒットエフェクトの見え方をまとめて調整します。\n"
            + "エフェクトのプレハブやマテリアルは他の演出と共有しているため、"
            + "ここでの設定は生成した瞬間のパーティクルにだけ掛かります。",
            MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("大きさ", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_scaleMultiplier"), ScaleLabel);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("見え方", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_opacityBoost"), OpacityLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_brightnessBoost"), BrightnessLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_lifetimeMultiplier"), LifetimeLabel);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "薄く見える主な原因は「表示時間が短いこと」です。\n"
            + "不透明度を上げても変わらないときは、表示時間や明るさを上げてください。",
            MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("適用先", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "FeedbackCue の「ヒット強調を適用」にチェックが入ったものだけが対象です。\n"
            + "現在の対象：Feedbacks/Trap/ の全 Cue と FC_Enemy_Damage（敵の被弾）。",
            MessageType.None);

        serializedObject.ApplyModifiedProperties();
    }
}
