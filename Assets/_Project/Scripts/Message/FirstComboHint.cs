using UnityEngine;

/// <summary>
/// チュートリアル完了後、プレイヤーが初めて規定コンボ数以上のコンボを決め切ったときに
/// IHone のヒントを一度だけ表示する。判定は「コンボが途切れた時点」で行う。
/// シーンへの配置は不要で、起動時に自身を生成して常駐する（MessageManager と同じ方式）。
/// </summary>
[DisallowMultipleComponent]
public sealed class FirstComboHint : MonoBehaviour
{
    private static FirstComboHint _instance;

    // セッション中に一度表示したら二度と出さない。リスポーンやシーン移動でも復活させない。
    private static bool _hasShown;

    [Header("Hint")]
    [TextArea(2, 4)]
    [SerializeField] private string _message =
        "うまくコンボを決められたね！！\nその調子！";

    // 何コンボ以上で褒めるか。1 では通常の単発ヒットでも成立してしまうため下限を 2 にしている。
    [SerializeField, Min(2)] private int _requiredCombo = 2;

    // 未設定の場合は IhoneHintSettings の共通キャラ画像が使われる。
    [SerializeField] private Texture2D _characterImageOverride;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _instance = null;
        _hasShown = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (_instance != null)
        {
            return;
        }

        new GameObject(nameof(FirstComboHint)).AddComponent<FirstComboHint>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        GameplayResultTracker.OnComboEnded += HandleComboEnded;
    }

    private void OnDisable()
    {
        GameplayResultTracker.OnComboEnded -= HandleComboEnded;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// コンボが途切れたときの通知。引数には途切れた時点のコンボ数が入る。
    /// 敵を倒し切った場合と、追撃が途切れて猶予が切れた場合の両方で呼ばれる。
    /// </summary>
    private void HandleComboEnded(int endedCombo)
    {
        // 表示済み・コンボ不足のときは、この時点で打ち切ってシーン内の探索を走らせない。
        if (_hasShown || endedCombo < _requiredCombo)
        {
            return;
        }

        if (!IsTutorialFinished())
        {
            return;
        }

        if (!IhoneHint.Show(_message, _characterImageOverride))
        {
            // MessageManager が用意できていない場合は表示できないので、次のコンボで再挑戦する。
            return;
        }

        _hasShown = true;
    }

    /// <summary>
    /// チュートリアルが終わっているかを判定する。
    /// TutorialController が存在しないシーン（本編ステージ）は、常に終了扱いとする。
    /// </summary>
    private static bool IsTutorialFinished()
    {
        TutorialController tutorial =
            FindFirstObjectByType<TutorialController>();

        return tutorial == null
            || tutorial.CurrentStep == TutorialStep.Complete;
    }
}
