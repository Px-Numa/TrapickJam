using UnityEngine;
using System;

[CreateAssetMenu(menuName = "Game/InventoryModel")]
public class InventoryModel: ScriptableObject
{
    // Hotbar（アイテムバー）の格納配列。トラップ定義そのもの（TrapInstance）を保持する。
    [SerializeField] private TrapInstance[] _itembarItems = new TrapInstance[9];
    // インベントリの格納配列。以前はアイコン（Sprite）のみを保持していたが、
    // 分類枠などトラップ固有情報をインベントリ側でも参照できるよう TrapInstance を直接保持する形に統一した。
    [SerializeField] private TrapInstance[] _inventoryItems = new TrapInstance[27];

    [Header("分類枠の画像")]
    // フィニッシュトラップ用の枠画像。スロットの分類枠 Image に差し込まれる（濃い赤系を想定）。
    [SerializeField] private Sprite _finishBorderSprite;
    // ムーブトラップ用の枠画像（水色系を想定）。
    [SerializeField] private Sprite _moveBorderSprite;

    public event Action<bool, int> OnItemChanged; // bool = isItembar, int = index

    //配列を読み取る
    public TrapInstance[] ItembarItems => _itembarItems;
    public TrapInstance[] InventoryItems => _inventoryItems;

    //インデックスを指定して特定のアイテムを読み取る
    public TrapInstance GetItembarItem(int index) => _itembarItems[index];
    public TrapInstance GetInventoryItem(int index) => _inventoryItems[index];

    // 分類に応じた枠画像を返す。UI スロット（HUDSlot／InventorySlot）が分類枠の表示に使用する。
    // 枠画像を差し替えたい場合はこの SO の _finishBorderSprite／_moveBorderSprite を変更すれば全スロットへ反映される。
    public Sprite GetCategoryBorderSprite(TrapInstance.TrapCategory category)
    {
        switch (category)
        {
            case TrapInstance.TrapCategory.Finish: return _finishBorderSprite;
            case TrapInstance.TrapCategory.Move:   return _moveBorderSprite;
            default:                               return null;
        }
    }

    //インデックスとアイテムを指定して特定のスロット情報を書き換える
    public void SetItembarItem(int index, TrapInstance def)
    {
        _itembarItems[index] = def;
        OnItemChanged?.Invoke(true, index);
    }
    public void SetInventoryItem(int index, TrapInstance def)
    {
        _inventoryItems[index] = def;
        OnItemChanged?.Invoke(false, index);
    }

    //スロット間のアイテムを入れ替える
    // itembar・inventory ともに TrapInstance を保持するようになったため、
    // どの組み合わせ（itembar↔itembar／inventory↔inventory／itembar↔inventory）でも
    // TrapInstance をそのまま入れ替える統一ロジックで処理する。
    public void SwapItems(bool fromIsItembar, int fromIndex, bool toIsItembar, int toIndex)
    {
        TrapInstance[] fromArray = fromIsItembar ? _itembarItems : _inventoryItems;
        TrapInstance[] toArray   = toIsItembar   ? _itembarItems : _inventoryItems;

        TrapInstance tmp = fromArray[fromIndex];
        fromArray[fromIndex] = toArray[toIndex];
        toArray[toIndex] = tmp;

        OnItemChanged?.Invoke(fromIsItembar, fromIndex);
        OnItemChanged?.Invoke(toIsItembar, toIndex);
    }
}
