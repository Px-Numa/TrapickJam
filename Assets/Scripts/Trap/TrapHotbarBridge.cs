using UnityEngine;

/// <summary>
/// HUDController の選択スロットを監視し、対応する TrapDefinition を
/// TrapPlacementController に渡すブリッジ。
/// InventoryModel._itembarItems（TrapDefinition[]）が単一データソース。
/// Inspector で InventoryModel の各スロットに TrapDefinition を直接セットする。
/// </summary>
public class TrapHotbarBridge : MonoBehaviour
{
    [SerializeField] private HUDController _hudController;
    [SerializeField] private TrapPlacementController _trapPlacementController;
    [SerializeField] private InventoryModel _inventoryModel;

    private int _lastSlot = -1;

    private void Start()
    {
        SyncSlot();
    }

    private void Update()
    {
        if (_hudController == null || _trapPlacementController == null) return;
        int current = _hudController.CurrentSlotIndex;
        if (current != _lastSlot) SyncSlot();
    }

    private void SyncSlot()
    {
        if (_hudController == null || _trapPlacementController == null) return;
        int slot = _hudController.CurrentSlotIndex;
        _lastSlot = slot;
        TrapDefinition def = (_inventoryModel != null && slot >= 0 && slot < _inventoryModel.ItembarItems.Length)
            ? _inventoryModel.GetItembarItem(slot)
            : null;
        _trapPlacementController.SetSelectedTrapDefinition(def);
    }
}
