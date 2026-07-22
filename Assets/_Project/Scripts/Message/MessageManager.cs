using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MessageManager : MonoBehaviour
{
    private readonly Queue<MessageSequence> _conversationQueue = new();
    private readonly Queue<MessageSequence> _hintQueue = new();

    private MessageRuntimeView _view;
    private MessageSequence _activeConversation;
    private MessageSequence _activeHint;
    private IDisposable _gameplayLockToken;
    private int _conversationPageIndex;
    private int _hintPageIndex;
    private int _visibleConversationCharacters;
    private int _visibleHintCharacters;
    private float _conversationCharacterProgress;
    private float _hintCharacterProgress;
    private float _hintRemainingSeconds;
    private int _conversationStartedFrame = -1;
    private Action _immediateHintRetryAction;
    private Action _immediateHintNextAction;

    public static MessageManager Instance { get; private set; }
    public bool IsConversationActive => _activeConversation != null;

    public event Action<MessageSequence> SequenceStarted;
    public event Action<MessageSequence> SequenceFinished;
    public event Action<MessageSequence, int> ConversationPageChanged;
    public event Action ConversationBecameIdle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (Instance != null || FindFirstObjectByType<MessageManager>() != null)
        {
            return;
        }

        new GameObject(nameof(MessageManager)).AddComponent<MessageManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        _view = GetComponent<MessageRuntimeView>();

        if (_view == null)
        {
            _view = gameObject.AddComponent<MessageRuntimeView>();
        }

        _view.HintRetryRequested += HandleHintRetryRequested;
        _view.HintNextRequested += HandleHintNextRequested;
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        if (_view != null)
        {
            _view.HintRetryRequested -= HandleHintRetryRequested;
            _view.HintNextRequested -= HandleHintNextRequested;
        }

        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
        Instance = null;
    }

    private void Update()
    {
        if (_activeConversation != null)
        {
            UpdateConversation();
            return;
        }

        if (_conversationQueue.Count > 0)
        {
            StartConversation(_conversationQueue.Dequeue());
            return;
        }

        UpdateHint();
    }

    public void Enqueue(MessageSequence sequence)
    {
        if (!IsValid(sequence))
        {
            Debug.LogWarning("[MessageManager] Empty message sequence was ignored.", sequence);
            return;
        }

        if (sequence.DisplayMode == MessageDisplayMode.Conversation)
        {
            if (_activeConversation == null && _conversationQueue.Count == 0)
            {
                StartConversation(sequence);
            }
            else
            {
                _conversationQueue.Enqueue(sequence);
            }
        }
        else
        {
            _hintQueue.Enqueue(sequence);
        }
    }

    public void ShowImmediateHint(string speaker, string text, Texture characterImage)
    {
        _hintQueue.Clear();
        _activeHint = null;
        _visibleHintCharacters = GetTextLength(text);
        _hintCharacterProgress = 0f;
        _hintRemainingSeconds = float.PositiveInfinity;
        _view.ShowHint(speaker, text, _visibleHintCharacters, characterImage);
    }

    public void SetImmediateHintRetryAction(Action action, bool visible, string label = "やり直す")
    {
        _immediateHintRetryAction = visible ? action : null;
        _view.SetHintRetryVisible(visible, label);
    }

    public void SetImmediateHintNextAction(Action action, bool visible, string label = "次へ")
    {
        _immediateHintNextAction = visible ? action : null;
        _view.SetHintNextVisible(visible, label);
    }

    public void HideImmediateHint()
    {
        if (_activeHint != null)
        {
            return;
        }

        _view.HideHint();
        _view.SetHintRetryVisible(false);
        _view.SetHintNextVisible(false);
        _immediateHintRetryAction = null;
        _immediateHintNextAction = null;
    }

    private void UpdateConversation()
    {
        MessagePage page = _activeConversation.Pages[_conversationPageIndex];
        UpdateVisibleCharacters(
            page.Text,
            _activeConversation.CharactersPerSecond,
            ref _visibleConversationCharacters,
            ref _conversationCharacterProgress
        );
        _view.ShowConversation(
            page.Speaker,
            page.Text,
            _visibleConversationCharacters,
            _activeConversation.GetCharacterImage(page)
        );

        if (Time.frameCount == _conversationStartedFrame || !WasAdvancePressed())
        {
            return;
        }

        int textLength = GetTextLength(page.Text);

        if (_visibleConversationCharacters < textLength)
        {
            _visibleConversationCharacters = textLength;
            _conversationCharacterProgress = 0f;
            _view.ShowConversation(
                page.Speaker,
                page.Text,
                _visibleConversationCharacters,
                _activeConversation.GetCharacterImage(page)
            );
            return;
        }

        _conversationPageIndex++;

        if (_conversationPageIndex >= _activeConversation.Pages.Count)
        {
            FinishConversation();
            return;
        }

        ResetConversationPage();
        ConversationPageChanged?.Invoke(_activeConversation, _conversationPageIndex);
    }

    private void UpdateHint()
    {
        if (_activeHint == null)
        {
            if (_hintQueue.Count == 0)
            {
                return;
            }

            StartHint(_hintQueue.Dequeue());
        }

        MessagePage page = _activeHint.Pages[_hintPageIndex];
        UpdateVisibleCharacters(
            page.Text,
            _activeHint.CharactersPerSecond,
            ref _visibleHintCharacters,
            ref _hintCharacterProgress
        );
        _view.ShowHint(page.Speaker, page.Text, _visibleHintCharacters, _activeHint.GetCharacterImage(page));

        if (_visibleHintCharacters < GetTextLength(page.Text))
        {
            return;
        }

        _hintRemainingSeconds -= Time.unscaledDeltaTime;

        if (_hintRemainingSeconds > 0f)
        {
            return;
        }

        _hintPageIndex++;

        if (_hintPageIndex >= _activeHint.Pages.Count)
        {
            FinishHint();
            return;
        }

        ResetHintPage();
    }

    private void StartConversation(MessageSequence sequence)
    {
        if (_activeHint != null)
        {
            _view.HideHint();
        }

        _activeConversation = sequence;
        _conversationPageIndex = 0;
        _conversationStartedFrame = Time.frameCount;
        _gameplayLockToken = GameplayLock.Acquire();
        ResetConversationPage();
        SequenceStarted?.Invoke(sequence);
        ConversationPageChanged?.Invoke(sequence, _conversationPageIndex);
    }

    private void FinishConversation()
    {
        MessageSequence finished = _activeConversation;
        _activeConversation = null;
        _view.HideConversation();
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
        SequenceFinished?.Invoke(finished);

        if (_activeConversation != null)
        {
            return;
        }

        if (_conversationQueue.Count > 0)
        {
            StartConversation(_conversationQueue.Dequeue());
            return;
        }

        ConversationBecameIdle?.Invoke();
    }

    private void StartHint(MessageSequence sequence)
    {
        _view.SetHintRetryVisible(false);
        _view.SetHintNextVisible(false);
        _immediateHintRetryAction = null;
        _immediateHintNextAction = null;
        _activeHint = sequence;
        _hintPageIndex = 0;
        ResetHintPage();
        SequenceStarted?.Invoke(sequence);
    }

    private void FinishHint()
    {
        MessageSequence finished = _activeHint;
        _activeHint = null;
        _view.HideHint();
        SequenceFinished?.Invoke(finished);
    }

    private void HandleHintRetryRequested()
    {
        _immediateHintRetryAction?.Invoke();
    }

    private void HandleHintNextRequested()
    {
        _immediateHintNextAction?.Invoke();
    }

    private void ResetConversationPage()
    {
        _visibleConversationCharacters = 0;
        _conversationCharacterProgress = 0f;
    }

    private void ResetHintPage()
    {
        _visibleHintCharacters = 0;
        _hintCharacterProgress = 0f;
        _hintRemainingSeconds = _activeHint.HintDisplaySeconds;
    }

    private static void UpdateVisibleCharacters(
        string text,
        float charactersPerSecond,
        ref int visibleCharacters,
        ref float characterProgress)
    {
        int textLength = GetTextLength(text);

        if (visibleCharacters >= textLength)
        {
            return;
        }

        characterProgress += charactersPerSecond * Time.unscaledDeltaTime;
        int charactersToReveal = Mathf.FloorToInt(characterProgress);

        if (charactersToReveal <= 0)
        {
            return;
        }

        characterProgress -= charactersToReveal;
        visibleCharacters = Mathf.Min(textLength, visibleCharacters + charactersToReveal);
    }

    private static bool WasAdvancePressed()
    {
        Mouse mouse = Mouse.current;

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        Keyboard keyboard = Keyboard.current;

        return keyboard != null
            && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
    }

    private static bool IsValid(MessageSequence sequence)
    {
        return sequence != null && sequence.Pages != null && sequence.Pages.Count > 0;
    }

    private static int GetTextLength(string text)
    {
        return string.IsNullOrEmpty(text) ? 0 : text.Length;
    }
}
