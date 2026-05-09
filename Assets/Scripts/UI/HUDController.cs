using UnityEngine;
using UnityEngine.InputSystem;

public class HUDController: MonoBehaviour
{
    [SerializeField] private GameObject _slotPrefab;
    [SerializeField] private InventoryModel _model;
    [SerializeField] private Transform _gridParent;
    private int _slotCount;   // スロット数
    private int _currentSlot = 1;  // 現在のスロット
    private bool _logicPaused = false; //インベントリの開閉状態に応じてロジックを止める
    private HUDSlot[] _slots;

    private void OnEnable()
    {
        if (_model != null) _model.OnItemChanged += OnModelItemChanged;
    }
    private void OnDisable()
    {
        if (_model != null) _model.OnItemChanged -= OnModelItemChanged;
    }

    private void Awake()
    {
        if (_slotPrefab == null) Debug.LogError("スロットを設定してください。", this);
        if (_model == null) Debug.LogError("InventoryModelを設定してください。", this);
        if (_gridParent == null) Debug.LogError("スロット配置用のPanelを設定してください。", this);

        _slotCount = _model.ItembarItems.Length;
        _slots = new HUDSlot[_slotCount];
        for (int i = 0; i < _slotCount; i++)
        {
            HUDSlot slot = Instantiate(_slotPrefab, _gridParent).GetComponent<HUDSlot>();
            slot.SetInfo(_model, i);
            slot.Refresh();
            _slots[i] = slot;
        }
        _slots[_currentSlot-1].SwitchFocus(); //一つのスロットをフォーカス
    }

    private void Update()
    {
        if (_logicPaused) return; //インベントリを開いている間は停止
        // スクロール操作
        Vector2 scroll = Mouse.current.scroll.ReadValue();// スクロール量を取得
        if (scroll.y != 0)
        {
            _slots[_currentSlot-1].SwitchFocus(); //古いスロットのフォーカス解除

            //スロットを切り替える
            if (scroll.y > 0)      _currentSlot--; //上スクロール
            else if (scroll.y < 0) _currentSlot++; // 下スクロール

            //範囲修正
            if (_currentSlot < 1) _currentSlot = _slotCount;
            else if (_currentSlot > _slotCount) _currentSlot = 1;
            Debug.Log("Current Slot: " + _currentSlot);

            _slots[_currentSlot-1].SwitchFocus(); //新しいスロットをフォーカス
        }   

        //数字キー操作
        var keyboard = Keyboard.current;
        if (keyboard.digit1Key.wasPressedThisFrame) SwitchTo(1);
        else if (keyboard.digit2Key.wasPressedThisFrame) SwitchTo(2);
        else if (keyboard.digit3Key.wasPressedThisFrame) SwitchTo(3);
        else if (keyboard.digit4Key.wasPressedThisFrame) SwitchTo(4);
        else if (keyboard.digit5Key.wasPressedThisFrame) SwitchTo(5);
        else if (keyboard.digit6Key.wasPressedThisFrame) SwitchTo(6);
        else if (keyboard.digit7Key.wasPressedThisFrame) SwitchTo(7);
        else if (keyboard.digit8Key.wasPressedThisFrame) SwitchTo(8);
        else if (keyboard.digit9Key.wasPressedThisFrame) SwitchTo(9);
    }

    //特定のスロットを更新
    private void OnModelItemChanged(bool isItembar, int index)
    {
        if (!isItembar) return; // HUD以外の変更ならスキップ
        if (index >= 0 && index < _slotCount) _slots[index].Refresh();
    }

    private void SwitchTo(int slotIndex)
    {
        if (slotIndex < 1 || slotIndex > _slotCount) return;

        _slots[_currentSlot - 1].SwitchFocus();
        _currentSlot = slotIndex;
        _slots[_currentSlot - 1].SwitchFocus();
    }

    //インベントリの開閉状態を取得
    public void SetLogicPaused(bool paused) => _logicPaused = paused;
    
}