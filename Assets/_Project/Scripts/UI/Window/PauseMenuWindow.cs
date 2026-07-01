using UnityEngine;

/// <summary>
/// ポーズ画面を管理するクラス。
/// </summary>
public class PauseMenuWindow : UIWindowBase
{
    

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