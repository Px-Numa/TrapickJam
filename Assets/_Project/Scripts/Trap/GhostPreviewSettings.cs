using UnityEngine;

/// <summary>
/// ゴーストプレビューの見た目に関する設定をまとめた値オブジェクト。
/// 個別パラメータを多数の引数として引き回す代わりに本構造体1つで受け渡すことで、
/// 演出パラメータを追加する際の改修箇所を「構造体への1フィールド追加」に最小化する
/// （TrapPlacementController・TrapGhostPreview 間のシグネチャ変更を不要にするための集約）。
/// Inspector からまとめて調整できるよう [System.Serializable] とする。
/// </summary>
[System.Serializable]
public struct GhostPreviewSettings
{
    [Header("Ghost Preview")]
    // プレビュー（ゴースト）の不透明度。0で完全透明、1で本体と同じ不透明。
    [SerializeField, Range(0f, 1f)] private float _alpha;
    // 設置不可のときにゴーストのベースカラーを寄せる色（Invalid Tint）。赤系で「置けない」ことを伝える。
    // 元色との Lerp 補間で適用し、α を補間強度として使う（1=完全にこの色、0=元色のまま）。
    [SerializeField] private Color _invalidTint;
    // 設置可のときのリム発光色（ホログラム風の青白）。
    [SerializeField] private Color _validRimColor;
    // 設置不可のときのリム発光色（警告の赤）。
    [SerializeField] private Color _invalidRimColor;
    // リム発光（フレネル）の鋭さ。小さいほど縁の光る範囲が広がる。
    [SerializeField, Range(0.5f, 8f)] private float _rimPower;
    // 形状に依存しない全体発光の強さ。0で無効。平らなトラップ（矢印など）でも均一に光らせる。
    [SerializeField, Range(0f, 1f)] private float _glowStrength;

    public float Alpha => _alpha;
    public Color InvalidTint => _invalidTint;
    public Color ValidRimColor => _validRimColor;
    public Color InvalidRimColor => _invalidRimColor;
    public float RimPower => _rimPower;
    public float GlowStrength => _glowStrength;
}
