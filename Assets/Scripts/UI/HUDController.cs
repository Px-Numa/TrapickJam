//using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HUDController: MonoBehaviour
{
    [SerializeField] GameObject slotPrefab;
    [SerializeField] ItembarModel model;
    [SerializeField] Transform gridParent;
    [SerializeField] int slotCount = 9;   // スロット数
    [SerializeField] int currentSlot = 1;  // 現在のスロット
    GameObject[] ItembarSlots; 
    Image[] ItembarSlotsImage; //アイテムバーのスロット(枠)
    Image[] ItembarItemsImage; //アイテムバーのアイテム画像

    void Start()
    {
        ItembarSlots = new GameObject[slotCount];
        ItembarSlotsImage = new Image[slotCount];
        ItembarItemsImage = new Image[slotCount];
        for (int i = 0; i < slotCount; i++)
        {
            ItembarSlots[i] = Instantiate(slotPrefab, gridParent);
            ItembarSlotsImage[i] = ItembarSlots[i].GetComponent<Image>();
            ItembarItemsImage[i] = ItembarSlots[i].transform.GetChild(0).GetComponent<Image>();
        }

        Refresh(); //アイテムバーを更新
        ItembarSlotsImage[0].color = Color.green;
    }

    void Update()
    {
        // スクロール操作
        Vector2 scroll = Mouse.current.scroll.ReadValue();// スクロール量を取得
        if (scroll.y != 0)
        {
            ItembarSlotsImage[currentSlot-1].color = Color.red; //フォーカスを解除

            if (scroll.y > 0) currentSlot--; //上スクロール
            else if (scroll.y < 0) currentSlot++;  // 下スクロール

            // 範囲内に収める
            if (currentSlot < 1) currentSlot = slotCount;
            else if (currentSlot > slotCount) currentSlot = 1;

            Debug.Log("Current Slot: " + currentSlot);
            ItembarSlotsImage[currentSlot-1].color = Color.green; //新しいスロットをフォーカス
        }   

        //数字キー操作
        var keyboard = Keyboard.current;//キーボードの現在の状態を取得
        if (keyboard.digit1Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 1;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit2Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 2;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit3Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 3;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit4Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 4;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit5Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 5;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit6Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 6;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit7Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 7;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit8Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 8;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit9Key.wasPressedThisFrame){
            ItembarSlotsImage[currentSlot-1].color = Color.red;
            currentSlot = 9;
            ItembarSlotsImage[currentSlot-1].color = Color.green;
        }
        
    }
    void Refresh()
    {
        for (int i = 0; i < slotCount; i++)
        {
            Sprite item = model.itembarItems[i];
            ItembarItemsImage[i].sprite = item;
            ItembarItemsImage[i].enabled = (item != null);
        }
    }
}