using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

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
    [SerializeField] private Vector2 _slotSize = new Vector2(108f, 108f);
    [SerializeField] private Vector2 _descriptionPanelSize = new Vector2(410f, 190f);
    [SerializeField] private Vector2 _descriptionPanelOffset = new Vector2(-28f, 34f);
    [SerializeField, Min(12f)] private float _descriptionTitleSize = 24f;
    [SerializeField, Min(12f)] private float _descriptionBodySize = 22f;

    private HUDSlot[] _slots; //アイテムバーのスロット群
    private int _slotCount; //アイテムバーのスロットの数
    private int _currentSlotIndex = 0;
    private RectTransform _descriptionPanel;
    private TextMeshProUGUI _descriptionTitleText;
    private TextMeshProUGUI _descriptionBodyText;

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
            slot.SetInfo(model, i, true);
            slot.Refresh();
            _slots[i] = slot;
        }

        if (_slots.Length > 0)
        {
            _slots[_currentSlotIndex].SwitchFocus();
        }

        CreateDescriptionPanel();
        UpdateDescriptionPanel();
    }

    private void Update()
    {
        if (GameplayLock.IsLocked || TimeController.IsPaused) return; //時間停止中または会話中は処理をスキップ
        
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
        UpdateDescriptionPanel();
    }

    public void RestoreSelectedSlot(int index)
    {
        if (_slots == null || _slots.Length == 0)
        {
            return;
        }

        int safeIndex = Mathf.Clamp(index, 0, _slots.Length - 1);
        if (safeIndex != _currentSlotIndex)
        {
            ChangeSlot(safeIndex);
            return;
        }

        OnCurrentSlotChanged?.Invoke(_currentSlotIndex);
        UpdateDescriptionPanel();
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

        if (index == _currentSlotIndex)
        {
            UpdateDescriptionPanel();
        }
    }

    private void CreateDescriptionPanel()
    {
        if (_descriptionPanel != null)
        {
            return;
        }

        GameObject panelObject = new GameObject("HotbarTrapDescription", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(transform, false);

        _descriptionPanel = panelObject.GetComponent<RectTransform>();
        _descriptionPanel.anchorMin = new Vector2(1f, 0f);
        _descriptionPanel.anchorMax = new Vector2(1f, 0f);
        _descriptionPanel.pivot = new Vector2(1f, 0f);
        _descriptionPanel.anchoredPosition = _descriptionPanelOffset;
        _descriptionPanel.sizeDelta = _descriptionPanelSize;
        _descriptionPanel.SetAsLastSibling();

        Image background = panelObject.GetComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.56f);
        background.raycastTarget = false;

        _descriptionTitleText = CreateDescriptionText("Title", _descriptionPanel, _descriptionTitleSize, FontStyles.Bold);
        RectTransform titleRect = _descriptionTitleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.66f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = new Vector2(16f, 0f);
        titleRect.offsetMax = new Vector2(-16f, -10f);
        _descriptionTitleText.alignment = TextAlignmentOptions.BottomLeft;
        _descriptionTitleText.color = new Color(1f, 0.88f, 0.48f);

        _descriptionBodyText = CreateDescriptionText("Body", _descriptionPanel, _descriptionBodySize, FontStyles.Bold);
        RectTransform bodyRect = _descriptionBodyText.rectTransform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 0.7f);
        bodyRect.offsetMin = new Vector2(16f, 14f);
        bodyRect.offsetMax = new Vector2(-16f, 0f);
        _descriptionBodyText.alignment = TextAlignmentOptions.TopLeft;
        _descriptionBodyText.color = Color.white;
        _descriptionBodyText.lineSpacing = 8f;
    }

    private static TextMeshProUGUI CreateDescriptionText(string objectName, Transform parent, float fontSize, FontStyles style)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontSizeMin = Mathf.Max(12f, fontSize - 6f);
        text.fontSizeMax = fontSize + 2f;
        text.enableAutoSizing = true;
        text.fontStyle = style;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        text.richText = true;

        return text;
    }

    private void UpdateDescriptionPanel()
    {
        if (_descriptionPanel == null || Model == null || _currentSlotIndex < 0 || _currentSlotIndex >= Model.HotbarSlots.Length)
        {
            return;
        }

        TrapSlot slot = Model.GetHotbarSlot(_currentSlotIndex);
        TrapInstance trap = slot != null && !slot.IsEmpty ? slot.TrapPrefab : null;
        bool shouldShow = trap != null;

        _descriptionPanel.gameObject.SetActive(shouldShow);

        if (!shouldShow)
        {
            return;
        }

        _descriptionTitleText.SetText(trap.DisplayName);
        _descriptionBodyText.SetText(TrapDescriptionFormatter.BuildShortOverviewText(trap));
    }
}
