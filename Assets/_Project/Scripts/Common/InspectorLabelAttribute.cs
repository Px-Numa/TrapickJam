using UnityEngine;

/// <summary>
/// Inspector に表示されるラベルを差し替える属性。
///
/// 既定では英語のフィールド名がそのまま並ぶため、意味が伝わりにくい項目に日本語名を付ける用途で使う。
/// 変わるのは表示だけで、シリアライズ名（＝保存済みの値との対応）には影響しない。
///
/// 使い方：
/// <code>
/// [InspectorLabel("ヒット強調を適用")]
/// [SerializeField] private bool _applyHitEmphasis;
/// </code>
/// </summary>
public sealed class InspectorLabelAttribute : PropertyAttribute
{
    public InspectorLabelAttribute(string label)
    {
        Label = label;
    }

    public string Label { get; }
}
