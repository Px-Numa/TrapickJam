using UnityEngine;
using UnityEngine.UI;

public class InventoryController : MonoBehaviour
{
    [SerializeField] private InventorySlot _slotPrefab; // インベントリ・アイテムバー両方のスロットPrefab。InventoryControllerはこのPrefabを複製してUIを構築する。
    [SerializeField] private InventoryModelProvider _inventoryModelProvider;

    private InventoryModel _subscribedModel;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;
    [SerializeField] private Transform _gridParentInventory; // インベントリのスロット配置用のPanel。InventoryControllerはこの子オブジェクトにInventorySlotを複製して配置する。
    [SerializeField] private Transform _gridParentItembar; // アイテムバーのスロット配置用のPanel。InventoryControllerはこの子オブジェクトにInventorySlotを複製して配置する。
    [SerializeField] private Vector2 _slotSize = new Vector2(96f, 96f); // インベントリ・アイテムバー両方のスロットのサイズ。InventoryControllerはこのサイズを元にInventorySlotを配置する。
    [SerializeField] private Vector2 _spacing = new Vector2(8f, 8f); // インベントリ・アイテムバー両方のスロットの間隔。InventoryControllerはこの値を元にInventorySlotを配置する。

    private InventorySlot[] _inventorySlots; // インベントリのスロット配列。InventoryControllerはこの配列を元にInventorySlotを管理する。
    private InventorySlot[] _hotbarSlots; // アイテムバーのスロット配列。InventoryControllerはこの配列を元にInventorySlotを管理する。
    private int _inventorySlotCount; // インベントリのスロット数。InventoryControllerはこの値を元にInventorySlotを管理する。
    private int _hotbarSlotCount; // アイテムバーのスロット数。InventoryControllerはこの値を元にInventorySlotを管理する。

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        _subscribedModel = Model;

        if (_subscribedModel != null)
        {
            _subscribedModel.OnSlotChanged += OnModelSlotChanged;
        }
    }

    private void OnDisable()
    {
        if (_subscribedModel != null)
        {
            _subscribedModel.OnSlotChanged -= OnModelSlotChanged;
            _subscribedModel = null;
        }
    }

    private void Start()
    {
        InventoryModel model = Model;

        if (model == null)
        {
            Debug.LogError("InventoryModelProviderまたはInventoryModelが未設定です。", this);
            return;
        }

        if (_slotPrefab == null)
        {
            Debug.LogError("InventorySlotのPrefabを設定してください。", this);
            return;
        }

        if (_gridParentInventory == null)
        {
            Debug.LogError("インベントリのスロット配置用のPanelを設定してください。", this);
            return;
        }

        if (_gridParentItembar == null)
        {
            Debug.LogError("アイテムバーのスロット配置用のPanelを設定してください。", this);
            return;
        }

        ClearExistingSlots(_gridParentInventory);
        ClearExistingSlots(_gridParentItembar);

        _inventorySlotCount = model.InventorySlots.Length;
        _inventorySlots = new InventorySlot[_inventorySlotCount];

        for (int i = 0; i < _inventorySlotCount; i++)
        {
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentInventory).GetComponent<InventorySlot>();
            slot.SetInfo(model, i, false);
            slot.Refresh();
            _inventorySlots[i] = slot;
        }

        _hotbarSlotCount = model.HotbarSlots.Length;
        _hotbarSlots = new InventorySlot[_hotbarSlotCount];

        for (int i = 0; i < _hotbarSlotCount; i++)
        {
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentItembar).GetComponent<InventorySlot>();
            slot.SetInfo(model, i, true);
            slot.Refresh();
            _hotbarSlots[i] = slot;
        }

        SetupGrid();
    }

    // InventoryControllerはこの関数を元にInventorySlotを配置する。
    private void SetupGrid()
    {
        if (_gridParentInventory is RectTransform inventoryRectTransform)
        {
            GridLayoutGroup inventoryGridLayout = inventoryRectTransform.GetComponent<GridLayoutGroup>();

            if (inventoryGridLayout != null)
            {
                inventoryGridLayout.cellSize = _slotSize;
                inventoryGridLayout.spacing = _spacing;
            }
        }

        if (_gridParentItembar is RectTransform hotbarRectTransform)
        {
            GridLayoutGroup hotbarGridLayout = hotbarRectTransform.GetComponent<GridLayoutGroup>();

            if (hotbarGridLayout != null)
            {
                hotbarGridLayout.cellSize = _slotSize;
                hotbarGridLayout.spacing = _spacing;
            }
        }
    }

    private void OnModelSlotChanged(bool isHotbar, int index)
    {
        InventorySlot[] targetSlots = isHotbar ? _hotbarSlots : _inventorySlots;

        if (targetSlots == null || index < 0 || index >= targetSlots.Length)
        {
            return;
        }

        // InventoryControllerはモデル変更通知を受けて該当スロットだけ再描画する。
        // 全スロット再描画を避け、Drag&Drop時の更新範囲を限定する。
        targetSlots[index].Refresh();
    }

    private void ClearExistingSlots(Transform parent)
    {
        if (parent == null)
        {
            return;
        }
        // Edit Modeや過去実行時に残ったSlot(Clone)があると、
        // 古い表示と現在のInventoryModel表示が重なって数がズレて見える。
        // 実行時生成前に必ず空にして、UI表示元を一つに限定する。
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }
}
