using UnityEngine;

public class InventoryController: MonoBehaviour
{
    [SerializeField] GameObject _slotPrefab;
    [SerializeField] InventoryModel _model;
    [SerializeField] Transform _gridParentInventory;
    [SerializeField] Transform _gridParentItembar;
    [SerializeField] int _inventorySlotCount; //9×3 
    [SerializeField] int _itembarSlotCount; 
    Slot[] _inventorySlots;
    Slot[] _itembarSlots;

    void Start()
    {
        // --- インベントリスロット生成 ---
        _inventorySlots = new Slot[_inventorySlotCount]; //空のスロット
        for (int i = 0; i < _inventorySlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            Slot slot = Instantiate(_slotPrefab, _gridParentInventory).GetComponent<Slot>();
            Debug.Log(slot._image); //nullと出る
            slot.SetInfo(_model, i, false);
            _inventorySlots[i] = slot;
        }

        // --- アイテムバースロット生成 ---
        _itembarSlots = new Slot[_itembarSlotCount];
        for (int i = 0; i < _itembarSlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            Slot slot = Instantiate(_slotPrefab, _gridParentItembar).GetComponent<Slot>();
            slot.SetInfo(_model, i, true);
            _itembarSlots[i] = slot;
        }

        Refresh();
    }

    void Refresh()
    {
        foreach (var slot in _inventorySlots) slot.Refresh();
        foreach (var slot in _itembarSlots) slot.Refresh();
    }
}
