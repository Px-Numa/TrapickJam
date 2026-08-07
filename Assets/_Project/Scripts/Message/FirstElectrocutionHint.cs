using UnityEngine;

/// <summary>
/// 水＋電気の属性反応（感電）を初めて起こしたとき、IHone のヒントを一度だけ表示する。
/// 反応の判定は <see cref="ElectrocutionReactionDefinition"/> の型で行うため、
/// 反応アセットを差し替えても文字列の指定を直す必要はない。
/// シーンへの配置は不要で、起動時に自身を生成して常駐する（<see cref="FirstComboHint"/> と同じ方式）。
/// </summary>
[DisallowMultipleComponent]
public sealed class FirstElectrocutionHint : MonoBehaviour
{
    private static FirstElectrocutionHint _instance;

    // セッション中に一度表示したら二度と出さない。リスポーンやシーン移動でも復活させない。
    private static bool _hasShown;

    [Header("Hint")]
    [TextArea(2, 4)]
    [SerializeField] private string _message =
        "やったね！\nモンスターが感電して大ダメージを受けたよ！";

    // 0 なら IhoneHintSettings の共通デフォルト秒数を使う。
    [SerializeField, Min(0f)] private float _displayDuration;

    // 未設定なら IhoneHintSettings の共通キャラ画像が使われる。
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

        new GameObject(nameof(FirstElectrocutionHint))
            .AddComponent<FirstElectrocutionHint>();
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
        EnemyElementStatus.OnAnyElementReaction += HandleElementReaction;
    }

    private void OnDisable()
    {
        EnemyElementStatus.OnAnyElementReaction -= HandleElementReaction;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 属性反応が起きたときの通知。感電（水＋電気）以外は無視する。
    /// 連鎖で複数体が感電しても、一度表示すれば以降は何もしない。
    /// </summary>
    private void HandleElementReaction(ReactionDefinition reaction)
    {
        if (_hasShown || reaction is not ElectrocutionReactionDefinition)
        {
            return;
        }

        bool shown = _displayDuration > 0f
            ? IhoneHint.Show(
                _message,
                _displayDuration,
                _characterImageOverride)
            : IhoneHint.Show(_message, _characterImageOverride);

        if (!shown)
        {
            // MessageManager が用意できていない場合は表示できないので、次の感電で再挑戦する。
            return;
        }

        _hasShown = true;
    }
}
