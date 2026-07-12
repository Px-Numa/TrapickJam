using UnityEngine;

/// <summary>
/// ボタンクリック時にUIウィンドウに対して行うイベントを収録したコンポーネント
/// </summary>
public class UIButtonWindowInteraction: MonoBehaviour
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

    public void OpenWindow()
    {
        if (!_window.IsOpen) _uiManager.OpenWindow(_window);
    }
}
