using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// UIへの入力処理を一元管理するクラス。
/// このコンポーネントは常にアクティブなGameObjectへアタッチすることを前提とする。
/// </summary>
public class UIWindowInputController : MonoBehaviour
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIWindowManager _uiManager;

    [Header("制御対象のUI")]
    [SerializeField] private InventoryWindow _inventoryWindow; //インベントリ画面
    [SerializeField] private PauseMenuWindow _pauseMenuWindow; //ポーズ画面

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null) return;

        HandleInventoryInput(keyboard);
        HandlePauseInput(keyboard);
    }

    /// <summary>
    /// インベントリ画面に対する入力を処理する。
    /// </summary>
    private void HandleInventoryInput(Keyboard keyboard)
    {
        if (!keyboard.eKey.wasPressedThisFrame) return;

        // 他UIが最前面なら開けない
        if (_uiManager.CurrentWindow != null && !_uiManager.IsTopWindow(_inventoryWindow)) return;
        // 入力が無効になってれば開けない
        if (!_inventoryWindow.CanOpen) return;

        if (_inventoryWindow.IsOpen)
        {
            _uiManager.CloseWindow(_inventoryWindow);
        }
        else
        {
            _uiManager.OpenWindow(_inventoryWindow);
        }
    }

    /// <summary>
    /// ポーズ画面に対する入力を処理する。
    /// </summary>
    private void HandlePauseInput(Keyboard keyboard)
    {
        if (!keyboard.escapeKey.wasPressedThisFrame) return;
        
        // 他UIが最前面なら開けない
        if (_uiManager.CurrentWindow != null && !_uiManager.IsTopWindow(_pauseMenuWindow)) return;
        

        if (_pauseMenuWindow.IsOpen)
        {
            _uiManager.CloseWindow(_pauseMenuWindow);
        }
        else
        {
            _uiManager.OpenWindow(_pauseMenuWindow);
        }
    }
}
