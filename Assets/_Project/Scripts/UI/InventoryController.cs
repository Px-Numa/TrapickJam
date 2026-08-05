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
    public static InventoryController Instance { get; private set; }
    public bool IsDraggingItem { get; set; }
    /// <summary>
    /// インベントリのスロットを配置するためのPanel。
    /// </summary>
    [SerializeField] private Transform _gridParentInventory;
    /// <summary>
    /// アイテムバーのスロットを配置するためのPanel。
    /// </summary>
    [SerializeField] private Transform _gridParentItembar;
    [SerializeField] private Vector2 _slotSize = new Vector2(96f, 96f); // インベントリ・アイテムバー両方のスロットのサイズ。InventoryControllerはこのサイズを元にInventorySlotを配置する。

    private InventorySlot[] _inventorySlots; // インベントリのスロット配列。InventoryControllerはこの配列を元にInventorySlotを管理する。
    private InventorySlot[] _hotbarSlots; // アイテムバーのスロット配列。InventoryControllerはこの配列を元にInventorySlotを管理する。

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        
        _subscribedModel = Model;

        if (_subscribedModel != null)
        {
            _subscribedModel.OnSlotChanged += OnModelSlotChanged;

            // インベントリとホットバーの全スロットを再描画
            if (_inventorySlots != null && _hotbarSlots != null)
            {
                foreach (var slot in _inventorySlots) slot.Refresh();
                foreach (var slot in _hotbarSlots) slot.Refresh();
            }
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

    void Awake() => Instance = this;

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

        _inventorySlots = new InventorySlot[model.InventorySlotCount];

        for (int i = 0; i < model.InventorySlotCount; i++)
        {
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentInventory).GetComponent<InventorySlot>();
            slot.SetInfo(model, i, false);
            slot.Refresh();
            _inventorySlots[i] = slot;
        }

        _hotbarSlots = new InventorySlot[model.HotbarSlotCount];

        for (int i = 0; i < model.HotbarSlotCount; i++)
        {
            InventorySlot slot = Instantiate(_slotPrefab, _gridParentItembar).GetComponent<InventorySlot>();
            slot.SetInfo(model, i, true);
            slot.Refresh();
            _hotbarSlots[i] = slot;
        }

        SetupGrid();
    }

    /// <summary>
    /// インベントリおよびアイテムバーにスロットを配置する。
    /// </summary>
    private void SetupGrid()
    {
        if (_gridParentInventory is RectTransform inventoryRectTransform)
        {
            GridLayoutGroup inventoryGridLayout = inventoryRectTransform.GetComponent<GridLayoutGroup>();

            if (inventoryGridLayout != null)
            {
                inventoryGridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                inventoryGridLayout.constraintCount = Model.InventorySlotColumn;

                //セルサイズを計算
                float width = inventoryRectTransform.rect.width;
                float height = inventoryRectTransform.rect.height;
                float cellWidth = width / Model.InventorySlotColumn;
                float cellHeight = height / Model.InventorySlotRow;
                float cell = Mathf.Min(cellWidth, cellHeight); // はみ出ない方を基準にする
                inventoryGridLayout.cellSize = new Vector2(cell, cell);
            }
        }

        if (_gridParentItembar is RectTransform hotbarRectTransform)
        {
            GridLayoutGroup hotbarGridLayout = hotbarRectTransform.GetComponent<GridLayoutGroup>();

            if (hotbarGridLayout != null)
            {
                hotbarGridLayout.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                hotbarGridLayout.constraintCount = 1;

                //セルサイズを計算
                float width = hotbarRectTransform.rect.width;
                float height = hotbarRectTransform.rect.height;
                float cellWidth = width / Model.HotbarSlotCount;
                float cellHeight = height;
                float cell = Mathf.Min(cellWidth, cellHeight);

                hotbarGridLayout.cellSize = new Vector2(cell, cell);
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
        if (parent == null) return;
        
        // Edit Modeや過去実行時に残ったSlot(Clone)があると、
        // 古い表示と現在のInventoryModel表示が重なって数がズレて見える。
        // 実行時生成前に必ず空にして、UI表示元を一つに限定する。
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }
}
