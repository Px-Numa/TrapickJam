using UnityEngine;
using UnityEngine.InputSystem;

public class UIController: MonoBehaviour
{
    [SerializeField] private GameObject _inventoryPanel;

    private void Awake()
    {
        if (_inventoryPanel == null) Debug.LogError("inventoryPanelが未設定です。", this);
    }
    private void Update()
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
