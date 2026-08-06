using UnityEditor;
using UnityEngine;

/// <summary>
/// <see cref="InspectorLabelAttribute"/> を付けたフィールドを、指定されたラベルで描画する。
/// ツールチップは元の <see cref="TooltipAttribute"/> のものをそのまま引き継ぐ。
/// </summary>
[CustomPropertyDrawer(typeof(InspectorLabelAttribute))]
public sealed class InspectorLabelDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        InspectorLabelAttribute target = (InspectorLabelAttribute)attribute;

        // label をそのまま書き換えると Unity 側で使い回されている GUIContent を汚す可能性があるため、
        // 表示用のインスタンスを別に作る。
        GUIContent replaced = new GUIContent(target.Label, label.tooltip);

        EditorGUI.PropertyField(position, property, replaced, true);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUI.GetPropertyHeight(property, label, true);
    }
}
