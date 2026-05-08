using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HUDController: MonoBehaviour
{
    [SerializeField] GameObject _slotPrefab;
    [SerializeField] InventoryModel _model;
    [SerializeField] Transform _gridParent;
    [SerializeField] int _slotCount;   // スロット数
    [SerializeField] int _currentSlot;  // 現在のスロット
    HUDSlot[] _slots;

    void Awake()
    {
        _slots = new HUDSlot[_slotCount];
        for (int i = 0; i < _slotCount; i++)
        {
            HUDSlot slot = Instantiate(_slotPrefab, _gridParent).GetComponent<HUDSlot>();
            slot.SetInfo(_model, i);
            _slots[i] = slot;
        }

        Refresh(); //アイテムバーを更新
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
        var keyboard = Keyboard.current;//キーボードの現在の状態を取得
        if (keyboard.digit1Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 1;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit2Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 2;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit3Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 3;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit4Key.wasPressedThisFrame){
           _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 4;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit5Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 5;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit6Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 6;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit7Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 7;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit8Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 8;
            _slots[_currentSlot-1].SwitchFocus();
        }
        else if (keyboard.digit9Key.wasPressedThisFrame){
            _slots[_currentSlot-1].SwitchFocus();
            _currentSlot = 9;
            _slots[_currentSlot-1].SwitchFocus();
        }
    }

    public void Refresh()
    {
        foreach (var slot in _slots) slot.Refresh();
    }
}