using UnityEngine;
using System;

[CreateAssetMenu(menuName = "Game/InventoryModel")]
public class InventoryModel: ScriptableObject
{
    [SerializeField] private TrapDefinition[] _itembarItems = new TrapDefinition[9];
    [SerializeField] private Sprite[] _inventoryItems = new Sprite[27];

    public event Action<bool, int> OnItemChanged; // bool = isItembar, int = index

    //配列を読み取る
    public TrapDefinition[] ItembarItems => _itembarItems;
    public Sprite[] InventoryItems => _inventoryItems;

    //インデックスを指定して特定のアイテムを読み取る
    public TrapDefinition GetItembarItem(int index) => _itembarItems[index];
    public Sprite GetInventoryItem(int index) => _inventoryItems[index];

    //インデックスとアイテムを指定して特定のスロット情報を書き換える
    public void SetItembarItem(int index, TrapDefinition def)
    {
        _itembarItems[index] = def;
        OnItemChanged?.Invoke(true, index);
    }
    public void SetInventoryItem(int index, Sprite sprite)
    {
        _inventoryItems[index] = sprite;
        OnItemChanged?.Invoke(false, index);
    }

    //スロット間のアイテムを入れ替える
    public void SwapItems(bool fromIsItembar, int fromIndex, bool toIsItembar, int toIndex)
    {
        if (fromIsItembar && toIsItembar)
        {
            TrapDefinition tmp = _itembarItems[fromIndex];
            _itembarItems[fromIndex] = _itembarItems[toIndex];
            _itembarItems[toIndex] = tmp;
        }
        else if (!fromIsItembar && !toIsItembar)
        {
            Sprite tmp = _inventoryItems[fromIndex];
            _inventoryItems[fromIndex] = _inventoryItems[toIndex];
            _inventoryItems[toIndex] = tmp;
        }
        else
        {
            // itembar ↔ inventory はアイコン表示のみ（TrapDefinitionは移動しない）
            Sprite fromSprite = fromIsItembar
                ? (_itembarItems[fromIndex] != null ? _itembarItems[fromIndex].Icon : null)
                : _inventoryItems[fromIndex];
            Sprite toSprite = toIsItembar
                ? (_itembarItems[toIndex] != null ? _itembarItems[toIndex].Icon : null)
                : _inventoryItems[toIndex];
            if (!fromIsItembar) _inventoryItems[fromIndex] = toSprite;
            if (!toIsItembar)   _inventoryItems[toIndex]   = fromSprite;
        }

        OnItemChanged?.Invoke(fromIsItembar, fromIndex);
        OnItemChanged?.Invoke(toIsItembar, toIndex);
    }
}
