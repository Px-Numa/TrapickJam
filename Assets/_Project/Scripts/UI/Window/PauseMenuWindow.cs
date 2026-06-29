using UnityEngine;

/// <summary>
/// ポーズ画面を管理するクラス。
/// </summary>
public class PauseMenuWindow : UIWindowBase
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIWindowManager _uiManager;

    /// <summary>
    /// Escキー入力を受け付けるかどうか。
    /// </summary>
    [SerializeField] private bool _inputEnabled = true;

    /// <summary>
    /// UIが開ける状態か。
    /// </summary>
    public override bool CanOpen => true;

    public override bool Open()
    {
        if(base.Open())
        {
            TimeController.Pause();
            return true;
        }
        else return false;
    }

    public override bool Close()
    {
        if(base.Close())
        {
            TimeController.Resume();
            return true;
        }
        else return false;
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

    /*ゲーム終了スクリプト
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