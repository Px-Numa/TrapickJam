using UnityEngine;

public sealed class TutorialMessageHudPresenter : MonoBehaviour
{
    [SerializeField] private UISlideHider _slideHider;

    private bool _subscribed;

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
        RestoreHudAfterMessage();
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
