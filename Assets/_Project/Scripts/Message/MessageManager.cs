using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MessageManager : MonoBehaviour
{
    // 会話はゲーム進行を止めるため、ヒントより優先して処理する。
    private readonly Queue<MessageSequence> _conversationQueue = new();
    // ヒントはゲーム進行を止めず、表示中のヒントが終わったら次を出す。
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

    public static MessageManager Instance { get; private set; }
    public bool IsConversationActive => _activeConversation != null;

    public event Action<MessageSequence> SequenceStarted;
    public event Action<MessageSequence> SequenceFinished;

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
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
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
            // 会話は入力ロックをすぐ有効にしたいので、待ちがなければ即開始する。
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
            // 文章表示中の決定入力はページ送りではなく全文表示に使う。
            _visibleConversationCharacters = textLength;
            _conversationCharacterProgress = 0.0f;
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
        _view.ShowHint(page.Text, _visibleHintCharacters, _activeHint.GetCharacterImage(page));

        if (_visibleHintCharacters < GetTextLength(page.Text))
        {
            return;
        }

        _hintRemainingSeconds -= Time.unscaledDeltaTime;

        if (_hintRemainingSeconds > 0.0f)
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
            // 会話中はヒントを隠す。状態は保持して、会話終了後に続きから再表示する。
            _view.HideHint();
        }

        _activeConversation = sequence;
        _conversationPageIndex = 0;
        _conversationStartedFrame = Time.frameCount;
        _gameplayLockToken = GameplayLock.Acquire();
        ResetConversationPage();
        SequenceStarted?.Invoke(sequence);
    }

    private void FinishConversation()
    {
        MessageSequence finished = _activeConversation;
        _activeConversation = null;
        _view.HideConversation();
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
        SequenceFinished?.Invoke(finished);

        if (_conversationQueue.Count > 0)
        {
            StartConversation(_conversationQueue.Dequeue());
        }
    }

    private void StartHint(MessageSequence sequence)
    {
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

    private void ResetConversationPage()
    {
        _visibleConversationCharacters = 0;
        _conversationCharacterProgress = 0.0f;
    }

    private void ResetHintPage()
    {
        _visibleHintCharacters = 0;
        _hintCharacterProgress = 0.0f;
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

        // 会話でGameplayLockが有効でも文字送りは止めない。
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
