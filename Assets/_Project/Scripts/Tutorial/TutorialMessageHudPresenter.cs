using UnityEngine;

public sealed class TutorialMessageHudPresenter : MonoBehaviour
{
    [SerializeField] private UISlideHider _slideHider;

    private bool _subscribed;
    private bool _hudSuppressed;

    public void Configure(UISlideHider slideHider)
    {
        _slideHider = slideHider;
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void Start()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void TrySubscribe()
    {
        if (_subscribed || MessageManager.Instance == null)
        {
            return;
        }

        MessageManager.Instance.SequenceStarted += HandleSequenceStarted;
        MessageManager.Instance.ConversationBecameIdle += HandleConversationBecameIdle;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || MessageManager.Instance == null)
        {
            return;
        }

        MessageManager.Instance.SequenceStarted -= HandleSequenceStarted;
        MessageManager.Instance.ConversationBecameIdle -= HandleConversationBecameIdle;
        _subscribed = false;
    }

    private void HandleSequenceStarted(MessageSequence sequence)
    {
        if (sequence == null || sequence.DisplayMode != MessageDisplayMode.Conversation)
        {
            return;
        }

        HideHudForMessage();
    }

    private void HandleConversationBecameIdle()
    {
        if (!_hudSuppressed)
        {
            RestoreHudAfterMessage();
        }
    }

    /// <summary>
    /// ストーリー導入など、会話が途切れてもゲームプレイHUDを戻したくない区間を設定する。
    /// </summary>
    public void SetHudSuppressed(bool suppressed)
    {
        _hudSuppressed = suppressed;

        if (suppressed)
        {
            _slideHider?.HideAllChildren(true);
        }
        else if (MessageManager.Instance == null || !MessageManager.Instance.IsConversationActive)
        {
            RestoreHudAfterMessage();
        }
    }

    public void ShowHintWhileHudSuppressed()
    {
        if (!_hudSuppressed || MessageManager.Instance == null)
        {
            return;
        }

        _slideHider?.ShowElement(MessageManager.Instance.HintRoot, true);
    }

    private void HideHudForMessage()
    {
        _slideHider?.HideAllChildren();
    }

    private void RestoreHudAfterMessage()
    {
        _slideHider?.ShowAllChildren();
    }
}
