using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// HUDを制御するコンポーネント。
/// HUDPanelにアタッチする。
/// </summary>
public class HUDController : MonoBehaviour
{
    /// <summary>
    /// HUD用のスロットPrefab。
    /// HUDControllerはこのPrefabを複製してUIを構築する。
    /// </summary>
    [SerializeField] private HUDSlot _slotPrefab;
    [SerializeField] private InventoryModelProvider _inventoryModelProvider;
    private InventoryModel _subscribedModel;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;

    /// <summary>
    /// スロットを並べるためのPanel(アイテムバー)。
    /// 複製したスロットをこの中に配置する。
    /// </summary>
    [SerializeField] private RectTransform _gridParent;
    /// <summary>
    /// HUDのスロットのサイズ。
    /// </summary>
    [SerializeField] private Vector2 _slotSize = new Vector2(96f, 96f);
    /// <summary>
    /// HUDのスロットの間隔。
    /// </summary>
    [SerializeField] private Vector2 _spacing = new Vector2(8f, 0f);

    private HUDSlot[] _slots; //アイテムバーのスロット群
    private int _slotCount; //アイテムバーのスロットの数
    private int _currentSlotIndex = 0;
    private bool _logicPaused;

    public int CurrentSlotIndex => _currentSlotIndex;
    public event System.Action<int> OnCurrentSlotChanged;


    private void OnEnable()
    {
        if (!Application.isPlaying) return;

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
            Debug.LogError("HUDSlotのPrefabを設定してください。", this);
            return;
        }

        if (_gridParent == null)
        {
            Debug.LogError("HUDスロット配置用のPanelを設定してください。", this);
            return;
        }

        SetupGrid();

        // GridParent配下に編集時生成や古いHUDSlotが残っている場合、
        // 実行時に重複表示されるため、起動時に一度クリアしてから生成する。
        ClearExistingSlots();

        _slotCount = model.HotbarSlots.Length;
        _slots = new HUDSlot[_slotCount];

        for (int i = 0; i < _slotCount; i++)
        {
            HUDSlot slot = Instantiate(_slotPrefab, _gridParent);
            slot.SetInfo(model, i);
            slot.Refresh();
            _slots[i] = slot;
        }

        if (_slots.Length > 0)
        {
            _slots[_currentSlotIndex].SwitchFocus();
        }
    }

    private void Update()
    {
        if (_logicPaused) return; //インベントリを開いている間は処理をスキップ
        
        if (_slots == null || _slots.Length == 0) return;

        HandleMouseScroll();
        HandleNumberKeys();
    }

    private void HandleMouseScroll()
    {
        Mouse mouse = Mouse.current;
        Vector2 scroll = mouse != null ? mouse.scroll.ReadValue() : Vector2.zero;

        if (scroll.y > 0f)      ChangeSlot(GetPreviousSlotIndex());
        else if (scroll.y < 0f) ChangeSlot(GetNextSlotIndex());
    }

    private void HandleNumberKeys()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null) return;
        
        if (keyboard.digit1Key.wasPressedThisFrame) ChangeSlot(0);
        else if (keyboard.digit2Key.wasPressedThisFrame) ChangeSlot(1);
        else if (keyboard.digit3Key.wasPressedThisFrame) ChangeSlot(2);
        else if (keyboard.digit4Key.wasPressedThisFrame) ChangeSlot(3);
        else if (keyboard.digit5Key.wasPressedThisFrame) ChangeSlot(4);
        else if (keyboard.digit6Key.wasPressedThisFrame) ChangeSlot(5);
        else if (keyboard.digit7Key.wasPressedThisFrame) ChangeSlot(6);
        else if (keyboard.digit8Key.wasPressedThisFrame) ChangeSlot(7);
        else if (keyboard.digit9Key.wasPressedThisFrame) ChangeSlot(8);
    }

    private void ChangeSlot(int index)
    {
        if (index < 0 || index >= _slotCount || index == _currentSlotIndex)
        {
            return;
        }

        // 選択状態はHUD表示だけの責務なので、モデルには保存せずHUDController内で管理する。
        _slots[_currentSlotIndex].SwitchFocus();
        _currentSlotIndex = index;
        _slots[_currentSlotIndex].SwitchFocus();

        // ホットバー選択を変更した瞬間に配置Controllerへ同期する。
        // Update順序に依存すると、見た目と消費スロットが1フレームずれる可能性がある。
        OnCurrentSlotChanged?.Invoke(_currentSlotIndex);
    }

    private int GetPreviousSlotIndex()
    {
        return _currentSlotIndex <= 0 ? _slotCount - 1 : _currentSlotIndex - 1;
    }

    private int GetNextSlotIndex()
    {
        return _currentSlotIndex >= _slotCount - 1 ? 0 : _currentSlotIndex + 1;
    }

    /// <summary>
    /// アイテムバーにスロットを配置する。
    /// </summary>
    private void SetupGrid()
    {
        GridLayoutGroup gridLayout = _gridParent.GetComponent<GridLayoutGroup>();

        if (gridLayout == null) return;

        gridLayout.cellSize = _slotSize;
        gridLayout.spacing = _spacing;
        gridLayout.constraint = GridLayoutGroup.Constraint.FixedRowCount;
        gridLayout.constraintCount = 1;
    }

    private void ClearExistingSlots()
    {
        for (int i = _gridParent.childCount - 1; i >= 0; i--)
        {
            Destroy(_gridParent.GetChild(i).gameObject);
        }
    }

    /// <summary>
    /// インベントリモデルの更新に応じて表示を更新するためのイベントハンドラ。
    /// InventoryModelが発火させる。
    /// </summary>
    private void OnModelSlotChanged(bool isHotbar, int index)
    {
        // アイテムバーのスロットじゃなければスキップ
        if (!isHotbar) return;
        
        // 不正なスロットアクセスであればスキップ
        if (_slots == null || index < 0 || index >= _slots.Length)　return;
        
        // HUDはホットバー表示のみ更新し、所持数や移動ルールには関与しない。
        _slots[index].Refresh();
    }

    /// <summary>
    /// インベントリを開いている間は、数字キーとスクロールによるホットバー選択を止める。
    /// </summary>
    public void SetLogicPaused(bool paused)
    {
        _logicPaused = paused;
    }
}