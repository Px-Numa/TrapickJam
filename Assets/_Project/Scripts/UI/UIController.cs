using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class UIController: MonoBehaviour
{
    [SerializeField] private GameObject _inventoryPanel;
    [SerializeField] private TrapPlacementController _trapPlacementController;
    private IDisposable _gameplayLockToken;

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
        if (current.eKey.wasPressedThisFrame)
        {
            bool isOpen = !_inventoryPanel.activeSelf;
            _inventoryPanel.SetActive(isOpen); // インベントリ画面の ON/OFF
            if (_trapPlacementController != null) _trapPlacementController.SetInputEnabled(!isOpen);
            if (isOpen) _gameplayLockToken = GameplayLock.Acquire();                // インベントリ表示中はゲームプレイをロック
            else        {_gameplayLockToken?.Dispose(); _gameplayLockToken = null;} // インベントリを閉じたら再開
        }
    }

    private void OnDisable()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }
}
