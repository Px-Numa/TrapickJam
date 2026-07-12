using UnityEngine;

/// <summary>
/// ボタンクリック時にUIウィンドウを閉じるイベントハンドラを収録したコンポーネント
/// </summary>
public class UIButtonCloseWindow: MonoBehaviour
{
    [SerializeField] private UIWindowManager _uiManager;
    [SerializeField] private UIWindowBase _window;

    private void Awake()
    {
        if(_uiManager==null) Debug.LogError("_uiManagerがセットされていません", this);
        if(_window==null) Debug.LogError("_windowがセットされていません", this);
    }

    public void CloseWindow()
    {
        if (_window.IsOpen) _uiManager.CloseWindow(_window);
    }
}
