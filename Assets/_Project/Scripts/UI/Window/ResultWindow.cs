using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// リザルト画面を管理するクラス。
/// </summary>
public class ResultWindow : UIWindowBase
{
    [SerializeField] private ConfirmDialogWindow _confirmDialogWindow; //タイトルに戻る確認ダイアログ
    [SerializeField] private Image _resultDisplay; //リザルト画面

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
            _resultDisplay.DOFade(1, 1.0f)
                            .SetEase(Ease.OutQuart)
                            .SetUpdate(true);
            _resultDisplay.transform.DOLocalMove(new Vector3(0, 0, 0), 1.0f)
                                    .SetEase(Ease.OutQuart)
                                    .SetUpdate(true);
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