using UnityEngine;
using UnityEngine.InputSystem;

public class UIController: MonoBehaviour
{
    [SerializeField] private GameObject _inventoryPanel;
    [SerializeField] private HUDController _hudLogic;
    [SerializeField] private TrapPlacementController _trapPlacementController;

    private void Awake()
    {
        if (_inventoryPanel == null) Debug.LogError("inventoryPanelが未設定です。", this);
        if (_hudLogic == null) Debug.LogError("HUDControllerが未設定です。", this);
        _inventoryPanel.SetActive(false); //インベントリ画面を非アクティブ化しておく
    }
    private void Update()
    {
        var current = Keyboard.current;

        // キーボード接続チェック
        if (current == null) return;

        // Eキーが押されたらインベントリ画面を切り替える
        if (current.eKey.wasPressedThisFrame)
        {
            bool isOpen = !_inventoryPanel.activeSelf;
            _inventoryPanel.SetActive(isOpen); // インベントリ画面の ON/OFF
            _hudLogic.SetLogicPaused(isOpen); // HUD処理の ON/OFF
            if (_trapPlacementController != null) _trapPlacementController.SetInputEnabled(!isOpen);
        }

    }
}
