using UnityEngine;

public class InventoryController: MonoBehaviour
{
    [SerializeField] GameObject _slotPrefab;
    [SerializeField] InventoryModel _model;
    [SerializeField] Transform _gridParentInventory;
    [SerializeField] Transform _gridParentItembar;
    [SerializeField] int _inventorySlotCount; //9×3 
    [SerializeField] int _itembarSlotCount; 
    InventorySlot[] _inventorySlots;
    InventorySlot[] _itembarSlots;

    void OnEnable()
    {
        if (_model != null) _model.OnItemChanged += OnModelItemChanged;
    }
    void OnDisable()
    {
        if (_model != null) _model.OnItemChanged -= OnModelItemChanged;
    }

    void Start()
    {
        // --- インベントリスロット生成 ---
        _inventorySlots = new InventorySlot[_inventorySlotCount]; //空のスロット
        for (int i = 0; i < _inventorySlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentInventory).GetComponent<InventorySlot>();
            slot.SetInfo(_model, i, false);
            slot.Refresh();
            _inventorySlots[i] = slot;
        }

        // --- アイテムバースロット生成 ---
        _itembarSlots = new InventorySlot[_itembarSlotCount];
        for (int i = 0; i < _itembarSlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentItembar).GetComponent<InventorySlot>();
            slot.SetInfo(_model, i, true);
            slot.Refresh();
            _itembarSlots[i] = slot;
        }
    }

    //特定のスロットを更新
    void OnModelItemChanged(bool isItembar, int index)
    {
        if (isItembar)
        {
            if (index >= 0 && index < _itembarSlotCount) _itembarSlots[index].Refresh();
        }
        else
        {
            if (index >= 0 && index < _inventorySlotCount) _inventorySlots[index].Refresh();
        }
    }
}
