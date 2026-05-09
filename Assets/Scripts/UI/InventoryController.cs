using UnityEditor;
using UnityEngine;

public class InventoryController: MonoBehaviour
{
    [SerializeField] private GameObject _slotPrefab;
    [SerializeField] private InventoryModel _model;
    [SerializeField] private Transform _gridParentInventory;
    [SerializeField] private Transform _gridParentItembar;
    private int _inventorySlotCount; //9×3 
    private int _itembarSlotCount; 
    private InventorySlot[] _inventorySlots;
    private InventorySlot[] _itembarSlots;

    private void OnEnable() => _model.OnItemChanged += OnModelItemChanged;
    private void OnDisable() => _model.OnItemChanged -= OnModelItemChanged;

    private void Awake()
    {
        if (_slotPrefab == null) Debug.LogError("スロットを設定してください。", this);
        if (_model == null) Debug.LogError("InventoryModelを設定してください。", this);
        if (_gridParentInventory == null) Debug.LogError("インベントリのスロット配置用のPanelを設定してください。", this);
        if (_gridParentItembar == null) Debug.LogError("アイテムバーのスロット配置用のPanelを設定してください。", this);

        // --- インベントリスロット生成 ---
        _inventorySlotCount = _model.InventoryItems.Length;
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
        _itembarSlotCount = _model.ItembarItems.Length;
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
    private void OnModelItemChanged(bool isItembar, int index)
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
