using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class InventoryController : MonoBehaviour
{
    [SerializeField] private GameObject _slotPrefab;
    [SerializeField] private InventoryModel _model;
    [SerializeField] private Transform _gridParentInventory;
    [SerializeField] private Transform _gridParentItembar;
    private int _inventorySlotCount; //9×3
    private int _itembarSlotCount;
    private InventorySlot[] _inventorySlots;
    private InventorySlot[] _itembarSlots;

    [Header("--- Layout ---")]
    [SerializeField] private Vector2 _inventoryPosition  = new Vector2(0f, 30f);
    [SerializeField] private Vector2 _inventorySizeDelta = new Vector2(0f, -60f);
    [SerializeField] private Vector2 _inventoryCellSize  = new Vector2(58f, 58f);
    [SerializeField] private Vector2 _inventorySpacing   = new Vector2(2f, 2f);
    [SerializeField] private Vector2 _itembarPosition    = new Vector2(0f, 0f);
    [SerializeField] private Vector2 _itembarSizeDelta   = new Vector2(0f, 60f);

    private void OnEnable()
    {
        if (Application.isPlaying && _model != null) _model.OnItemChanged += OnModelItemChanged;
    }

    private void OnDisable()
    {
        if (Application.isPlaying && _model != null) _model.OnItemChanged -= OnModelItemChanged;
    }

    private void Awake()
    {
        ApplyLayout();
        if (!Application.isPlaying) return;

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

    private void OnValidate() => ApplyLayout();

    private void Update()
    {
        if (!Application.isPlaying) ApplyLayout();
    }

    private void ApplyLayout()
    {
        if (_gridParentInventory is RectTransform rtInv)
        {
            rtInv.anchoredPosition = _inventoryPosition;
            rtInv.sizeDelta        = _inventorySizeDelta;
            var grid = rtInv.GetComponent<GridLayoutGroup>();
            if (grid != null) { grid.cellSize = _inventoryCellSize; grid.spacing = _inventorySpacing; }
        }
        if (_gridParentItembar is RectTransform rtBar)
        {
            rtBar.anchoredPosition = _itembarPosition;
            rtBar.sizeDelta        = _itembarSizeDelta;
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
