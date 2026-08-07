using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MessageManager : MonoBehaviour
{
    [Header("Typewriter Sound")]
    [SerializeField] private bool _typewriterSoundEnabled = true;
    [SerializeField] [Range(0f, 1f)] private float _typewriterVolume = 0.075f;
    [SerializeField] [Min(0.01f)] private float _typewriterMinimumInterval = 0.045f;
    [SerializeField] [Min(100f)] private float _typewriterFrequency = 520f;
    [SerializeField] [Min(0.005f)] private float _typewriterClipDuration = 0.032f;

    private readonly Queue<MessageSequence> _conversationQueue = new();
    private readonly Queue<MessageSequence> _hintQueue = new();

    private MessageRuntimeView _view;
    private AudioSource _typewriterAudioSource;
    private AudioClip _typewriterClip;
    private float _nextTypewriterSoundTime;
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
    private bool _isImmediateHintVisible;
    private bool _initialized;

    public static MessageManager Instance { get; private set; }
    public bool IsConversationActive => _activeConversation != null;
    public RectTransform HintRoot => _view != null ? _view.HintRoot : null;

    /// <summary>
    /// 会話・ヒント（キュー経由／即時のいずれか）を表示中かどうか。
    /// 割り込みたくないヒントの表示可否判定に使う。
    /// </summary>
    public bool IsMessageVisible =>
        _activeConversation != null
        || _activeHint != null
        || _isImmediateHintVisible;

    /// <summary>
    /// 最後に会話・ヒントの表示が終わった時刻（<see cref="Time.unscaledTime"/> 基準）。
    /// 一度も表示していない場合は <see cref="float.NegativeInfinity"/> のままなので、
    /// 「終了から何秒空いたか」を測る側は常に十分な間隔が空いている扱いになる。
    /// </summary>
    public float LastMessageEndUnscaledTime { get; private set; } =
        float.NegativeInfinity;

    public event Action<MessageSequence> SequenceStarted;
    public event Action<MessageSequence> SequenceFinished;
    public event Action<MessageSequence, int> ConversationPageChanged;
    public event Action ConversationBecameIdle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        GetOrCreate();
    }

    public static MessageManager GetOrCreate()
    {
        if (Instance != null)
        {
            return Instance;
        }

        MessageManager existing = FindFirstObjectByType<MessageManager>();
        if (existing != null)
        {
            existing.Initialize();
            return Instance;
        }

        return new GameObject(nameof(MessageManager))
            .AddComponent<MessageManager>();
    }

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _initialized = true;
        Instance = this;
        DontDestroyOnLoad(gameObject);
        _view = GetComponent<MessageRuntimeView>();

        if (_view == null)
        {
            _view = gameObject.AddComponent<MessageRuntimeView>();
        }

        EnsureTypewriterAudio();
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
        ShowImmediateHint(
            speaker,
            text,
            characterImage,
            float.PositiveInfinity
        );
    }

    public void ShowImmediateHint(
        string speaker,
        string text,
        Texture characterImage,
        float duration)
    {
        _hintQueue.Clear();
        _activeHint = null;
        _visibleHintCharacters = GetTextLength(text);
        _hintCharacterProgress = 0f;
        _hintRemainingSeconds = duration;
        _isImmediateHintVisible = true;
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

        // 何も出ていない状態で呼ばれることもあるため、実際に消えたときだけ終了時刻を更新する。
        bool wasVisible = _isImmediateHintVisible;

        _view.HideHint();
        _view.SetHintRetryVisible(false);
        _view.SetHintNextVisible(false);
        _immediateHintRetryAction = null;
        _immediateHintNextAction = null;
        _isImmediateHintVisible = false;
        _hintRemainingSeconds = 0f;

        if (wasVisible)
        {
            StampMessageEndTime();
        }
    }

    public void HideAllHints()
    {
        // 何も出ていない状態で呼ばれることもあるため、実際に消えたときだけ終了時刻を更新する。
        bool wasVisible = _activeHint != null || _isImmediateHintVisible;

        _hintQueue.Clear();
        _activeHint = null;
        _hintPageIndex = 0;
        _visibleHintCharacters = 0;
        _hintCharacterProgress = 0f;
        _hintRemainingSeconds = 0f;
        _isImmediateHintVisible = false;
        _immediateHintRetryAction = null;
        _immediateHintNextAction = null;

        _view.HideHint();
        _view.SetHintRetryVisible(false);
        _view.SetHintNextVisible(false);

        if (wasVisible)
        {
            StampMessageEndTime();
        }
    }

    /// <summary>
    /// 会話・ヒントの表示が終わった時刻を記録する。
    /// 「前のメッセージから何秒空いたか」を条件にするヒントが参照する。
    /// </summary>
    private void StampMessageEndTime()
    {
        LastMessageEndUnscaledTime = Time.unscaledTime;
    }

    private void UpdateConversation()
    {
        MessagePage page = _activeConversation.Pages[_conversationPageIndex];
        int previousVisibleCharacters = _visibleConversationCharacters;
        int revealedCharacters = UpdateVisibleCharacters(
            page.Text,
            _activeConversation.CharactersPerSecond,
            ref _visibleConversationCharacters,
            ref _conversationCharacterProgress
        );
        PlayTypewriterSoundIfNeeded(page.Text, previousVisibleCharacters, revealedCharacters);
        _view.ShowConversation(
            page.Speaker,
            page.Text,
            _visibleConversationCharacters,
            _activeConversation.GetCharacterImage(page),
            page.Layout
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
                _activeConversation.GetCharacterImage(page),
                page.Layout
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
        PlayActiveConversationPageEmphasis();
        ConversationPageChanged?.Invoke(_activeConversation, _conversationPageIndex);
    }

    private void UpdateHint()
    {
        if (_activeHint == null)
        {
            if (_hintQueue.Count == 0)
            {
                UpdateImmediateHintLifetime();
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

    /// <summary>
    /// 表示中の会話と待機中の会話キューを強制的に破棄する。
    /// デバッグ操作や演出の割り込みから呼ぶ想定で、通常の読み終わりとは区別するため
    /// SequenceFinished は発火させない（購読側が続きの進行を始めてしまうため）。
    /// </summary>
    public void CancelConversation()
    {
        _conversationQueue.Clear();

        if (_activeConversation == null)
        {
            return;
        }

        _activeConversation = null;
        _conversationPageIndex = 0;
        _visibleConversationCharacters = 0;
        _conversationCharacterProgress = 0f;

        if (_view != null)
        {
            _view.HideConversation();
        }

        // 会話開始時に取得したロックを必ず返し、操作不能のまま取り残されないようにする。
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
        StampMessageEndTime();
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
        PlayActiveConversationPageEmphasis();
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
        StampMessageEndTime();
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
        _isImmediateHintVisible = false;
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
        StampMessageEndTime();
        SequenceFinished?.Invoke(finished);
    }

    private void UpdateImmediateHintLifetime()
    {
        if (!_isImmediateHintVisible ||
            float.IsPositiveInfinity(_hintRemainingSeconds))
        {
            return;
        }

        _hintRemainingSeconds -= Time.unscaledDeltaTime;
        if (_hintRemainingSeconds <= 0f)
        {
            HideImmediateHint();
        }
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

    private void PlayActiveConversationPageEmphasis()
    {
        if (_activeConversation == null
            || _conversationPageIndex < 0
            || _conversationPageIndex >= _activeConversation.Pages.Count)
        {
            return;
        }

        _view.PlayConversationEmphasis(_activeConversation.Pages[_conversationPageIndex].Emphasis);
    }

    private void ResetHintPage()
    {
        _visibleHintCharacters = 0;
        _hintCharacterProgress = 0f;
        _hintRemainingSeconds = _activeHint.HintDisplaySeconds;
    }

    private static int UpdateVisibleCharacters(
        string text,
        float charactersPerSecond,
        ref int visibleCharacters,
        ref float characterProgress)
    {
        int textLength = GetTextLength(text);

        if (visibleCharacters >= textLength)
        {
            return 0;
        }

        characterProgress += charactersPerSecond * Time.unscaledDeltaTime;
        int charactersToReveal = Mathf.FloorToInt(characterProgress);

        if (charactersToReveal <= 0)
        {
            return 0;
        }

        characterProgress -= charactersToReveal;
        int previousVisibleCharacters = visibleCharacters;
        visibleCharacters = Mathf.Min(textLength, visibleCharacters + charactersToReveal);
        return visibleCharacters - previousVisibleCharacters;
    }

    private void PlayTypewriterSoundIfNeeded(string text, int previousVisibleCharacters, int revealedCharacters)
    {
        if (!_typewriterSoundEnabled
            || revealedCharacters <= 0
            || _typewriterClip == null
            || _typewriterAudioSource == null
            || Time.unscaledTime < _nextTypewriterSoundTime
            || !ContainsAudibleCharacter(text, previousVisibleCharacters, revealedCharacters))
        {
            return;
        }

        _typewriterAudioSource.pitch = UnityEngine.Random.Range(0.9f, 1.08f);
        _typewriterAudioSource.PlayOneShot(_typewriterClip, _typewriterVolume);
        _nextTypewriterSoundTime = Time.unscaledTime + _typewriterMinimumInterval;
    }

    private static bool ContainsAudibleCharacter(string text, int startIndex, int length)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        int visibleIndex = 0;
        int start = Mathf.Max(0, startIndex);
        int end = start + length;
        bool insideTag = false;

        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (character == '<')
            {
                insideTag = true;
                continue;
            }

            if (insideTag)
            {
                if (character == '>')
                {
                    insideTag = false;
                }

                continue;
            }

            if (visibleIndex >= end)
            {
                break;
            }

            if (visibleIndex >= start && !char.IsWhiteSpace(character))
            {
                return true;
            }

            visibleIndex++;
        }

        return false;
    }

    private void EnsureTypewriterAudio()
    {
        if (_typewriterAudioSource == null)
        {
            _typewriterAudioSource = gameObject.AddComponent<AudioSource>();
            _typewriterAudioSource.playOnAwake = false;
            _typewriterAudioSource.loop = false;
            _typewriterAudioSource.spatialBlend = 0f;
            _typewriterAudioSource.ignoreListenerPause = true;
        }

        _typewriterClip ??= CreateToneClip("RuntimeTypewriterTick", _typewriterFrequency, _typewriterClipDuration);
    }

    private static AudioClip CreateToneClip(string name, float frequency, float duration)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = (float)i / sampleCount;
            float envelope = 1f - progress;
            float wave = Mathf.Sin(t * frequency * Mathf.PI * 2f);
            float square = wave >= 0f ? 1f : -1f;
            samples[i] = (wave * 0.42f + square * 0.58f) * envelope * envelope;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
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
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int count = 0;
        bool insideTag = false;

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<')
            {
                insideTag = true;
            }
            else if (insideTag && text[i] == '>')
            {
                insideTag = false;
            }
            else if (!insideTag)
            {
                count++;
            }
        }

        return count;
    }
}
