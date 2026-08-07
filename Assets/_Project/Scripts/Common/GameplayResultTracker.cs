using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public struct GameplayResultSnapshot
{
    [SerializeField] private int _totalScore;
    [SerializeField] private int _maxCombo;
    [SerializeField] private int _defeatedEnemyCount;
    [SerializeField] private float _clearTime;

    public int TotalScore => _totalScore;
    public int MaxCombo => _maxCombo;
    public int DefeatedEnemyCount => _defeatedEnemyCount;
    public float ClearTime => _clearTime;

    public GameplayResultSnapshot(int totalScore, int maxCombo, int defeatedEnemyCount, float clearTime)
    {
        _totalScore = totalScore;
        _maxCombo = maxCombo;
        _defeatedEnemyCount = defeatedEnemyCount;
        _clearTime = clearTime;
    }
}

public enum ScoreGainType
{
    ComboHit,
    EnemyDefeat,
    ElementReaction,
    Overkill,
}

[DefaultExecutionOrder(-100)]
public class GameplayResultTracker : MonoBehaviour
{
    public static GameplayResultTracker Instance { get; private set; }
    public static event Action<GameplayResultSnapshot> OnResultChanged;
    public static event Action<GameplayResultSnapshot> OnRunCompleted;
    public static event Action<int, ScoreGainType> OnScoreAdded;
    public static event Action<int> OnEnemyDefeatScoreAdded;
    public static event Action<int> OnEnemyDefeatedWithCombo;
    public static event Action<int> OnComboEnded;

    [Header("Score")]
    [SerializeField, Min(0)] private int _comboHitBaseScore = 10;
    [SerializeField, Min(0)] private int _enemyDefeatBaseScore = 100;
    [SerializeField, Min(0)] private int _elementReactionScore = 300;   // 属性反応1回あたりの定数スコア
    [SerializeField] private float[] _comboScoreMultipliers = { 1f, 3f, 6f, 10f, 20f, 30f, 50f, 80f, 100f };

#if UNITY_EDITOR
    [Header("Debug")]
    [SerializeField] private KeyCode _debugResultLogKey = KeyCode.F9;
#endif

    private int _totalScore;
    private int _maxCombo;
    private int _lastActiveCombo;
    private int _lastEndedComboFrame = -1;
    private int _lastEndedComboInFrame;
    private int _defeatedEnemyCount;
    private float _runStartTime;
    private GameplayResultSnapshot _completedResult;
    private bool _isCompleted;

    public GameplayResultSnapshot CurrentResult => _isCompleted
        ? _completedResult
        : BuildSnapshot(GetElapsedTime());

#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void DisableRuntimeDebugUi()
    {
        UnityEngine.Rendering.DebugManager.instance.enableRuntimeUI = false;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance()
    {
        if (Instance != null)
        {
            return;
        }

        GameObject trackerObject = new GameObject(nameof(GameplayResultTracker));
        DontDestroyOnLoad(trackerObject);
        trackerObject.AddComponent<GameplayResultTracker>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResetRun();
    }

    private void OnEnable()
    {
        ComboTracker.OnAnyComboChanged += HandleComboChanged;
        EnemyController.OnAnyEnemyDied += HandleEnemyDied;
        EnemyElementStatus.OnAnyElementReaction += HandleElementReaction;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        ComboTracker.OnAnyComboChanged -= HandleComboChanged;
        EnemyController.OnAnyEnemyDied -= HandleEnemyDied;
        EnemyElementStatus.OnAnyElementReaction -= HandleElementReaction;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (Input.GetKeyDown(_debugResultLogKey))
        {
            LogCurrentResult();
        }
    }
#endif

    public void BeginRun()
    {
        ResetRun();
    }

    public GameplayResultSnapshot CompleteRun()
    {
        if (!_isCompleted)
        {
            _completedResult = BuildSnapshot(GetElapsedTime());
            _isCompleted = true;
            OnRunCompleted?.Invoke(_completedResult);
            RaiseResultChanged();
        }

        return _completedResult;
    }

    public void RestoreCheckpoint(GameplayResultSnapshot snapshot)
    {
        _totalScore = snapshot.TotalScore;
        _maxCombo = snapshot.MaxCombo;
        _lastActiveCombo = 0;
        _lastEndedComboFrame = -1;
        _lastEndedComboInFrame = 0;
        _defeatedEnemyCount = snapshot.DefeatedEnemyCount;
        _runStartTime = Time.time - Mathf.Max(0f, snapshot.ClearTime);
        _completedResult = default;
        _isCompleted = false;
        RaiseResultChanged();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool hasGameplayHud = FindFirstObjectByType<PlayerFaceFeedback>(FindObjectsInactive.Include) != null;
        if (_isCompleted && !hasGameplayHud)
        {
            RaiseResultChanged();
            return;
        }

        ResetRun();
        if (hasGameplayHud)
        {
            ScoreDisplay.EnsureInScene();
        }
    }

    private void HandleComboChanged(int combo)
    {
        if (_isCompleted)
        {
            return;
        }

        if (combo <= 0)
        {
            PublishComboEnded();
            return;
        }

        _lastActiveCombo = combo;
        _maxCombo = Mathf.Max(_maxCombo, combo);
        int addedScore = CalculateComboScore(combo);
        _totalScore += addedScore;
        OnScoreAdded?.Invoke(addedScore, ScoreGainType.ComboHit);
        RaiseResultChanged();
    }

    private void HandleEnemyDied(EnemyController enemy)
    {
        if (_isCompleted)
        {
            return;
        }

        int combo = enemy != null && enemy.ComboTracker != null
            ? enemy.ComboTracker.CurrentCombo
            : 0;

        int defeatedCombo = Mathf.Max(combo, _lastActiveCombo);

        _maxCombo = Mathf.Max(_maxCombo, defeatedCombo);
        _defeatedEnemyCount++;
        int addedScore = CalculateEnemyDefeatScore();
        _totalScore += addedScore;
        OnScoreAdded?.Invoke(addedScore, ScoreGainType.EnemyDefeat);
        OnEnemyDefeatScoreAdded?.Invoke(addedScore);
        OnEnemyDefeatedWithCombo?.Invoke(defeatedCombo);
        AddOverkillBonus(enemy);
        PublishComboEnded(defeatedCombo);
        RaiseResultChanged();
    }

    // 死亡猶予（赤点滅）中に蓄積した超過ダメージをスコアへ変換する。
    // 猶予中に一度も追撃していない敵は超過が 0 になるため、加算も表示も行わない。
    private void AddOverkillBonus(EnemyController enemy)
    {
        int overkillDamage = enemy != null ? enemy.OverkillDamage : 0;
        if (overkillDamage <= 0)
        {
            return;
        }

        int bonus = Mathf.RoundToInt(overkillDamage * OverkillSettings.Resolve().BonusMultiplier);
        if (bonus <= 0)
        {
            return;
        }

        _totalScore += bonus;
        OnScoreAdded?.Invoke(bonus, ScoreGainType.Overkill);
    }

    private void HandleElementReaction(ReactionDefinition reaction)
    {
        if (_isCompleted)
        {
            return;
        }

        // 反応の種類に関わらず、1回につき定数スコアを加算する。
        _totalScore += _elementReactionScore;
        OnScoreAdded?.Invoke(_elementReactionScore, ScoreGainType.ElementReaction);
        RaiseResultChanged();
    }

    private int CalculateComboScore(int combo)
    {
        return Mathf.RoundToInt(_comboHitBaseScore * GetComboMultiplier(combo));
    }

    private int CalculateEnemyDefeatScore()
    {
        return _enemyDefeatBaseScore;
    }

    public static float GetComboScoreMultiplier(int combo)
    {
        if (Instance == null)
        {
            return 1f;
        }

        return Instance.GetComboMultiplier(combo);
    }

    private float GetComboMultiplier(int combo)
    {
        if (combo <= 1 || _comboScoreMultipliers == null || _comboScoreMultipliers.Length == 0)
        {
            return 1f;
        }

        int index = Mathf.Min(combo - 1, _comboScoreMultipliers.Length - 1);
        return Mathf.Max(1f, _comboScoreMultipliers[index]);
    }

    private void PublishComboEnded(int combo = 0)
    {
        int endedCombo = Mathf.Max(combo, _lastActiveCombo);
        _lastActiveCombo = 0;

        if (endedCombo >= 2)
        {
            if (_lastEndedComboFrame == Time.frameCount && endedCombo <= _lastEndedComboInFrame)
            {
                return;
            }

            _lastEndedComboFrame = Time.frameCount;
            _lastEndedComboInFrame = endedCombo;
            OnComboEnded?.Invoke(endedCombo);
        }
    }

    private void ResetRun()
    {
        _totalScore = 0;
        _maxCombo = 0;
        _lastActiveCombo = 0;
        _lastEndedComboFrame = -1;
        _lastEndedComboInFrame = 0;
        _defeatedEnemyCount = 0;
        _runStartTime = Time.time;
        _completedResult = default;
        _isCompleted = false;
        RaiseResultChanged();
    }

    private float GetElapsedTime()
    {
        return Mathf.Max(0f, Time.time - _runStartTime);
    }

    private GameplayResultSnapshot BuildSnapshot(float clearTime)
    {
        return new GameplayResultSnapshot(_totalScore, _maxCombo, _defeatedEnemyCount, clearTime);
    }

    private void LogCurrentResult()
    {
        GameplayResultSnapshot result = CurrentResult;
        Debug.Log(
            "[GameplayResult] "
            + $"TotalScore={result.TotalScore:N0}, "
            + $"MaxCombo={result.MaxCombo}, "
            + $"DefeatedEnemies={result.DefeatedEnemyCount}, "
            + $"ClearTime={result.ClearTime:0.00}s",
            this);
    }

    private void RaiseResultChanged()
    {
        OnResultChanged?.Invoke(CurrentResult);
    }
}
