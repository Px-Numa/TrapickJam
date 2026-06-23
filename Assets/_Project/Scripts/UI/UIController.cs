using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class UIController: MonoBehaviour
{
    [SerializeField] private GameObject _inventoryPanel;
    [SerializeField] private TrapPlacementController _trapPlacementController;
    private IDisposable _gameplayLockToken;
    private bool _inventoryInputEnabled = true;

    public bool IsInventoryOpen => _inventoryPanel != null && _inventoryPanel.activeSelf;
    public event Action<bool> InventoryOpenChanged;

    private void Awake()
    {
        if (_inventoryPanel == null)
        {
            Debug.LogError("inventoryPanelが未設定です。", this);
            return;
        }
        _inventoryPanel.SetActive(false); //インベントリ画面を非アクティブ化しておく
    }
    private void Update()
    {
        var current = Keyboard.current;

        // キーボード接続チェック
        if (current == null) return;

        // Eキーが押されたらインベントリ画面を切り替える
        if (_inventoryInputEnabled && current.eKey.wasPressedThisFrame)
        {
            SetInventoryOpen(!IsInventoryOpen);
        }
    }

    public void SetInventoryInputEnabled(bool enabled)
    {
        _inventoryInputEnabled = enabled;
    }

    public void SetInventoryInteractionEnabled(bool enabled)
    {
        if (_inventoryPanel == null) return;

        CanvasGroup canvasGroup = _inventoryPanel.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
        {
            canvasGroup = _inventoryPanel.AddComponent<CanvasGroup>();
        }

        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }

    public void SetInventoryOpen(bool isOpen)
    {
        if (_inventoryPanel == null || _inventoryPanel.activeSelf == isOpen) return;

        _inventoryPanel.SetActive(isOpen); // インベントリ画面の ON/OFF
        if (_trapPlacementController != null) _trapPlacementController.SetInputEnabled(!isOpen);
        if (isOpen) _gameplayLockToken = GameplayLock.Acquire();                // インベントリ表示中はゲームプレイをロック
        else        {_gameplayLockToken?.Dispose(); _gameplayLockToken = null;} // インベントリを閉じたら再開
        InventoryOpenChanged?.Invoke(isOpen);
    }

    private void OnDisable()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }
}
