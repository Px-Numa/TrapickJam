using UnityEngine;
using UnityEngine.InputSystem;

public class UIController: MonoBehaviour
{
    [SerializeField] GameObject _inventoryPanel;
    void Update()
    {
        var current = Keyboard.current;

        // キーボード接続チェック
        if (current == null) return;
        
        // Eキーが押されたらインベントリ画面を切り替える
        if (current.eKey.wasPressedThisFrame)
        {   
            _inventoryPanel.SetActive(!_inventoryPanel.activeSelf);
            Debug.Log("Eキーが押された！");
        }

    }
}
