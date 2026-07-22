using System;
using UnityEngine;

public sealed class TutorialHintView : MonoBehaviour
{
    private const string SpeakerName = "IHone";

    private Texture _characterImage;

    public event Action ResetRequested;
    public event Action NextRequested;

    public void Show(string title, string body, string status = "")
    {
        string text = string.IsNullOrWhiteSpace(status) ? body : status;
        ShowGuideText(text);
    }

    public void SetStatus(string status)
    {
        ShowGuideText(status);
    }

    public void SetResetButtonVisible(bool visible)
    {
        MessageManager.Instance?.SetImmediateHintRetryAction(
            visible ? RequestReset : null,
            visible,
            "やり直す");
    }

    public void SetNextButtonVisible(bool visible)
    {
        MessageManager.Instance?.SetImmediateHintNextAction(
            visible ? RequestNext : null,
            visible,
            "次へ");
    }

    public void SetCharacterImage(Texture image)
    {
        _characterImage = image;
    }

    public void Hide()
    {
        MessageManager.Instance?.HideImmediateHint();
    }

    public void RequestReset()
    {
        ResetRequested?.Invoke();
    }

    public void RequestNext()
    {
        NextRequested?.Invoke();
    }

    private void ShowGuideText(string text)
    {
        if (MessageManager.Instance == null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        MessageManager.Instance.ShowImmediateHint(SpeakerName, text, _characterImage);
    }
}
