using UnityEngine;
using UnityEngine.InputSystem;

public class HUDController: MonoBehaviour
{
    [SerializeField] GameObject _slotPrefab;
    [SerializeField] InventoryModel _model;
    [SerializeField] Transform _gridParent;
    [SerializeField] int _slotCount;   // スロット数
    [SerializeField] int _currentSlot;  // 現在のスロット
    HUDSlot[] _slots;

    void OnEnable()
    {
        if (_model != null) _model.OnItemChanged += OnModelItemChanged;
    }
    void OnDisable()
    {
        if (_model != null) _model.OnItemChanged -= OnModelItemChanged;
    }

    void Awake()
    {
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

    void Update()
    {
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
    void OnModelItemChanged(bool isItembar, int index)
    {
        if (!isItembar) return; // HUD以外の変更ならスキップ
        if (index >= 0 && index < _slotCount) _slots[index].Refresh();
    }

    /*public void Refresh()
    {
        foreach (var slot in _slots) slot.Refresh();
    }*/

    void SwitchTo(int slotIndex)
    {
        if (slotIndex < 1 || slotIndex > _slotCount) return;

        _slots[_currentSlot - 1].SwitchFocus();
        _currentSlot = slotIndex;
        _slots[_currentSlot - 1].SwitchFocus();
    }
}