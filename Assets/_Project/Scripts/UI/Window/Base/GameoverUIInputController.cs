using UnityEngine;
using UnityEngine.InputSystem;

public class GameoverUIInputController : MonoBehaviour
{
    [SerializeField] private UIWindowManager _uiManager;

    [SerializeField] private ConfirmDialogWindow _confirmDialogWindow; //タイトルに戻る確認ダイアログ

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Update()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null) return;

        HandleTitleBackInput(mouse);
    }



    private void HandleTitleBackInput(Mouse mouse)
    {
        if (!mouse.leftButton.wasPressedThisFrame) return;

        if (_confirmDialogWindow.IsOpen)
        {
            return;
        }
        else
        {
            _uiManager.OpenWindow(_confirmDialogWindow);
        }
    }
}
