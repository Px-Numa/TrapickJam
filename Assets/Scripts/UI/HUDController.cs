//using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HUDController: MonoBehaviour
{
    [SerializeField] GameObject slotPrefab;
    [SerializeField] GameObject itemImagePrefab;
    [SerializeField] Transform gridParent;
    [SerializeField] int slotCount = 9;   // スロット数
    [SerializeField] int currentSlot = 1;  // 現在のスロット
    GameObject[] Itembar; 
    Image[] ItembarImages; 

    void Start()
    {
        ItembarImages = new Image[slotCount];
        Itembar = new GameObject[slotCount];
        for (int i = 0; i < slotCount; i++)
        {
            Itembar[i] = Instantiate(slotPrefab, gridParent);
            ItembarImages[i] = Itembar[i].GetComponent<Image>();
            Instantiate(itemImagePrefab, Itembar[i].transform);
        }
        ItembarImages[0].color = Color.green;
    }

    void Update()
    {
        // スクロール操作
        Vector2 scroll = Mouse.current.scroll.ReadValue();// スクロール量を取得
        if (scroll.y != 0)
        {
            ItembarImages[currentSlot-1].color = Color.red; //フォーカスを解除

            if (scroll.y > 0) currentSlot--; //上スクロール
            else if (scroll.y < 0) currentSlot++;  // 下スクロール

            // 範囲内に収める
            if (currentSlot < 1) currentSlot = slotCount;
            else if (currentSlot > slotCount) currentSlot = 1;

            Debug.Log("Current Slot: " + currentSlot);
            ItembarImages[currentSlot-1].color = Color.green; //新しいスロットをフォーカス
        }   

        //数字キー操作
        var keyboard = Keyboard.current;//キーボードの現在の状態を取得
        if (keyboard.digit1Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 1;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit2Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 2;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit3Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 3;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit4Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 4;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit5Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 5;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit6Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 6;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit7Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 7;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit8Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 8;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        else if (keyboard.digit9Key.wasPressedThisFrame){
            ItembarImages[currentSlot-1].color = Color.red;
            currentSlot = 9;
            ItembarImages[currentSlot-1].color = Color.green;
        }
        
    }
}