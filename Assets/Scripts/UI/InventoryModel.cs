using UnityEngine;
using System;

[CreateAssetMenu(menuName = "Game/InventoryModel")]
public class InventoryModel: ScriptableObject
{
    [SerializeField] private Sprite[] _itembarItems = new Sprite[9]; 
    [SerializeField] private Sprite[] _inventoryItems = new Sprite[27];

    public event Action<bool, int> OnItemChanged; // bool = isItembar, int = index

    //配列を読み取る
    public Sprite[] ItembarItems => _itembarItems;
    public Sprite[] InventoryItems => _inventoryItems;

    //インデックスを指定して特定のアイテムを読み取る
    public Sprite GetItembarItem(int index) => _itembarItems[index];
    public Sprite GetInventoryItem(int index) => _inventoryItems[index];

    //インデックスとアイテム画像を指定して特定のスロット情報を書き換える
    public void SetItembarItem(int index, Sprite sprite)
    {
        _itembarItems[index] = sprite;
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
        Sprite fromItem = fromIsItembar
            ? _itembarItems[fromIndex]
            : _inventoryItems[fromIndex];

        Sprite toItem = toIsItembar
            ? _itembarItems[toIndex]
            : _inventoryItems[toIndex];

        if (fromIsItembar)
            _itembarItems[fromIndex] = toItem;
        else
            _inventoryItems[fromIndex] = toItem;

        if (toIsItembar)
            _itembarItems[toIndex] = fromItem;
        else
            _inventoryItems[toIndex] = fromItem;

        OnItemChanged?.Invoke(fromIsItembar, fromIndex);
        OnItemChanged?.Invoke(toIsItembar, toIndex);
    }
}
