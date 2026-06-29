using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// UIへの入力処理を一元管理するクラス。
/// このコンポーネントは常にアクティブなGameObjectへアタッチすることを前提とする。
/// </summary>
public class UIInputController : MonoBehaviour
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIManager _uiManager;

    [Header("制御対象のUI")]
    [SerializeField] private IUIWindow _inventoryController; //インベントリ画面
    [SerializeField] private PauseMenuController _pauseMenuController; //ポーズ画面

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
        if (_uiManager.CurrentWindow != null &&
            !ReferenceEquals(_uiManager.CurrentWindow, _inventoryController))
        {
            return;
        }

        if (_inventoryController.IsOpen)
        {
            _uiManager.CloseWindow(_inventoryController);
        }
        else
        {
            _uiManager.OpenWindow(_inventoryController);
        }
    }

    /// <summary>
    /// ポーズ画面に対する入力を処理する。
    /// </summary>
    private void HandlePauseInput(Keyboard keyboard)
    {
        if (!keyboard.escapeKey.wasPressedThisFrame) return;
        
        // 他UIが最前面なら開けない
        if (_uiManager.CurrentWindow != null && !ReferenceEquals(_uiManager.CurrentWindow, _pauseMenuController))
        {
            return;
        }

        if (_pauseMenuController.IsOpen)
        {
            _uiManager.CloseWindow(_pauseMenuController);
        }
        else
        {
            _uiManager.OpenWindow(_pauseMenuController);
        }
    }
}
