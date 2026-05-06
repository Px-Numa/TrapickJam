using UnityEngine;
using UnityEngine.InputSystem;

public class UIController: MonoBehaviour
{
    [SerializeField] GameObject inventoryPanel;
    void Update()
    {
        var current = Keyboard.current;

        // キーボード接続チェック
        if (current == null)
        {
            // キーボードが接続されていないと
            // Keyboard.currentがnullになる
            return;
        }
        //Debug.Log("a");
        // Eキーが押された瞬間かどうか
        if (current.eKey.wasPressedThisFrame)
        {   
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
            Debug.Log("Eキーが押された！");
        }

    }
}
