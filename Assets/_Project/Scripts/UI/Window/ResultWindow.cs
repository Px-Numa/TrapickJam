using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// リザルト画面を管理するクラス。
/// </summary>
public class ResultWindow : UIWindowBase
{
    [SerializeField] private ConfirmDialogWindow _confirmDialogWindow; //タイトルに戻る確認ダイアログ

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Update()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null) return;

        OpenConfirmDialog(mouse);
    }
    public override bool Open()
    {
        if(base.Open())
        {
            TimeController.Pause();
            return true;
        }
        else return false;
    }

    private void OpenConfirmDialog(Mouse mouse)
    {
        if (!mouse.leftButton.wasPressedThisFrame) return;

        if (!_confirmDialogWindow.IsOpen)
        {
            _uiManager.OpenWindow(_confirmDialogWindow);
        }
    }
}