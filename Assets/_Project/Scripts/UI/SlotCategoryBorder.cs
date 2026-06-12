using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// スロット（HUDSlot／InventorySlot）共通の「分類枠 Image」更新ロジックを集約するヘルパー。
/// 枠表示の仕様（表示／非表示の条件や Sprite の決定）を一箇所にまとめることで、
/// 2クラス間でのロジック重複と修正漏れを防ぐ。
/// </summary>
public static class SlotCategoryBorder
{
    /// <summary>
    /// 指定スロットの分類枠 Image を、格納トラップの分類に応じて更新する。
    /// <para>・border が未割り当て（null）          → 何もしない（枠 Image を持たないスロット構成への保険）</para>
    /// <para>・トラップが入っていない（def == null） → 枠を非表示</para>
    /// <para>・分類に対応する枠 Sprite が未割り当て   → 白い空枠が出るのを防ぐため枠を非表示</para>
    /// <para>・それ以外                              → 分類に応じた枠 Sprite を設定して表示</para>
    /// </summary>
    public static void Apply(Image border, TrapInstance def, InventoryModel model)
    {
        if (border == null) return;

        if (def == null)
        {
            border.enabled = false;
            return;
        }

        Sprite sprite = model.GetCategoryBorderSprite(def.Category);
        border.sprite = sprite;
        border.enabled = (sprite != null);
    }
}
