using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// ポーズ画面を管理するクラス。
/// </summary>
public class PauseMenuController : UIWindowBase
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIManager _uiManager;

    /// <summary>
    /// Escキー入力を受け付けるかどうか。
    /// </summary>
    [SerializeField] private bool _inputEnabled = true;

    /// <summary>
    /// UIが開ける状態か。
    /// </summary>
    public override bool CanOpen => true;

    /// <summary>
    /// 毎フレーム入力を監視し、状況に応じてウィンドウの開閉処理を行う。
    /// </summary>
    private void Update()
    {
        Debug.Log("bbbbbbb");
        if (!_inputEnabled) return;
        
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (!keyboard.escapeKey.wasPressedThisFrame)
        {
            Debug.Log("aaaaaaaaaaaaaaaa");
            return;
        }

        // 他UIが最前面なら何もしない
        if (_uiManager.CurrentWindow != null && !ReferenceEquals(_uiManager.CurrentWindow, this)) return;
        
        if (IsOpen) _uiManager.CloseWindow(this);
        else        _uiManager.OpenWindow(this);
    }

    /// <summary>
    /// ポーズ画面を開く。
    /// </summary>
    public override void Open()
    {
        base.Open();
        Debug.Log("Pause Open");
    }

    /// <summary>
    /// ポーズ画面を閉じる。
    /// </summary>
    public override void Close()
    {
        base.Close();
        Debug.Log("Pause Close");
    }

    /// <summary>
    /// Escキー入力の有効・無効を切り替える。
    /// </summary>
    public void SetInputEnabled(bool enabled)
    {
        _inputEnabled = enabled;
    }

    /// <summary>
    /// Resumeボタンから呼ぶ。
    /// </summary>
    public void ResumeGame()
    {
        _uiManager.CloseWindow(this);
    }

    /// <summary>
    /// Titleボタンから呼ぶ。
    /// </summary>
    public void ReturnToTitle()
    {
        Debug.Log("タイトルへ戻る");
    }

    /*
    /// <summary>
    /// Quitボタンから呼ぶ。
    /// </summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }*/
}