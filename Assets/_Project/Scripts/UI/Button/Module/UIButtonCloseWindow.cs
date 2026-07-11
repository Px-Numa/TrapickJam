using UnityEngine;

/// <summary>
/// ボタンクリック時にUIウィンドウを閉じるイベントハンドラを収録したコンポーネント
/// </summary>
public class UIButtonCloseWindow: MonoBehaviour
{
    [SerializeField] private UIWindowManager _uiManager;
    [SerializeField] private PauseMenuWindow _pauseMenuWindow;

    private void Awake()
    {
        if(_uiManager==null) Debug.LogError("_uiManagerがセットされていません");
        if(_pauseMenuWindow==null) Debug.LogError("_pauseMenuWindowがセットされていません");
    }

    public void ClosePauseMenu()
    {
        if (_pauseMenuWindow.IsOpen) _uiManager.CloseWindow(_pauseMenuWindow);
    }
}
