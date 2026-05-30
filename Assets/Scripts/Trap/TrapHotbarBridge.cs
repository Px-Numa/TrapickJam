using UnityEngine;

public class TrapHotbarBridge : MonoBehaviour
{
    [SerializeField] private HUDController _hudController;
    [SerializeField] private TrapPlacementController _trapPlacementController;
    [SerializeField] private InventoryModelProvider _inventoryModelProvider;

    private InventoryModel _subscribedModel;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;

    private int _lastSlot = -1;

    private void OnEnable()
    {
        _subscribedModel = Model;

        if (_subscribedModel != null)
        {
            _subscribedModel.OnSlotChanged += OnInventorySlotChanged;
        }

        if (_hudController != null)
        {
            _hudController.OnCurrentSlotChanged += OnCurrentSlotChanged;
        }
    }

    private void OnDisable()
    {
        if (_subscribedModel != null)
        {
            _subscribedModel.OnSlotChanged -= OnInventorySlotChanged;
            _subscribedModel = null;
        }

        if (_hudController != null)
        {
            _hudController.OnCurrentSlotChanged -= OnCurrentSlotChanged;
        }
    }

    private void OnCurrentSlotChanged(int index)
    {
        // 選択変更と同じフレームで配置しても、消費対象スロットが古いままにならないよう即時同期する。
        SyncSlot();
    }

    private void Start()
    {
        SyncSlot();
    }

    private void Update()
    {
        if (_hudController == null || _trapPlacementController == null)
        {
            return;
        }

        int current = _hudController.CurrentSlotIndex;

        if (current != _lastSlot)
        {
            SyncSlot();
        }
    }

    private void OnInventorySlotChanged(bool isHotbar, int index)
    {
        if (!isHotbar || _hudController == null)
        {
            return;
        }

        if (index != _hudController.CurrentSlotIndex)
        {
            return;
        }

        // 配置で最後の1個を消費した場合、選択スロット番号は変わらない。
        // そのため、スロット内容の変更通知でも選択罠を同期し、プレビュー残留を防ぐ。
        SyncSlot();
    }

    private void SyncSlot()
    {
        if (_hudController == null || _trapPlacementController == null)
        {
            return;
        }

        int slotIndex = _hudController.CurrentSlotIndex;
        _lastSlot = slotIndex;

        InventoryModel model = Model;
        TrapSlot slot = null;

        if (model != null && slotIndex >= 0 && slotIndex < model.HotbarSlots.Length)
        {
            slot = model.GetHotbarSlot(slotIndex);
        }

        TrapInstance trapPrefab = slot != null && !slot.IsEmpty ? slot.TrapPrefab : null;

        _trapPlacementController.SetSelectedTrap(trapPrefab);

        // 配置Controllerへ選択中スロット番号も渡し、配置時の所持数消費元を明確にする。
        _trapPlacementController.SetSelectedHotbarSlot(slotIndex);
    }
}