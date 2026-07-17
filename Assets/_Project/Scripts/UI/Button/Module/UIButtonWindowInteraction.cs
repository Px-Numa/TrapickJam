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
        //nullチェック
        if (!(
            ComponentValidator.Validate(_uiManager, this) &
            ComponentValidator.Validate(_window, this)
        )) enabled = false;   
    }

    public void CloseWindow()
    {
        if (!enabled) return;
        if (_window.IsOpen) _uiManager.CloseWindow(_window);
    }

    public void OpenWindow()
    {
        if (!enabled) return;
        if (!_window.IsOpen) _uiManager.OpenWindow(_window);
    }
}
