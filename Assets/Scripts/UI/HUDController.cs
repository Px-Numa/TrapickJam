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
    Image[] _itembarSlots; //アイテムバーのスロット(枠)
    Image[] _itembarItems; //アイテムバーのアイテム画像

    void Awake()
    {
        GameObject[] slots = new GameObject[_slotCount];
        _itembarSlots = new Image[_slotCount];
        _itembarItems = new Image[_slotCount];
        for (int i = 0; i < _slotCount; i++)
        {
            slots[i] = Instantiate(_slotPrefab, _gridParent);
            _itembarSlots[i] = slots[i].GetComponent<Image>();
            _itembarItems[i] = slots[i].transform.GetChild(0).GetComponent<Image>();
        }

        Refresh(); //アイテムバーを更新
        _itembarSlots[_currentSlot-1].color = Color.green; //一つのスロットをフォーカス
    }

    void Update()
    {
        // スクロール操作
        Vector2 scroll = Mouse.current.scroll.ReadValue();// スクロール量を取得
        if (scroll.y != 0)
        {
            _itembarSlots[_currentSlot-1].color = Color.red; //フォーカスを解除

            if (scroll.y > 0) _currentSlot--; //上スクロール
            else if (scroll.y < 0) _currentSlot++;  // 下スクロール

            // 範囲内に収める
            if (_currentSlot < 1) _currentSlot = _slotCount;
            else if (_currentSlot > _slotCount) _currentSlot = 1;

            Debug.Log("Current Slot: " + _currentSlot);
            _itembarSlots[_currentSlot-1].color = Color.green; //新しいスロットをフォーカス
        }   

        //数字キー操作
        var keyboard = Keyboard.current;//キーボードの現在の状態を取得
        if (keyboard.digit1Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 1;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit2Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 2;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit3Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 3;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit4Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 4;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit5Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 5;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit6Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 6;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit7Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 7;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit8Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 8;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit9Key.wasPressedThisFrame){
            _itembarSlots[_currentSlot-1].color = Color.red;
            _currentSlot = 9;
            _itembarSlots[_currentSlot-1].color = Color.green;
        }
        
    }
    
    public void Refresh()
    {
        //アイテムバーを更新
        for (int i = 0; i < _slotCount; i++)
        {
            Sprite item = _model.ItembarItems[i];
            _itembarItems[i].sprite = item;
            _itembarItems[i].enabled = (item != null);
        }
    }
}