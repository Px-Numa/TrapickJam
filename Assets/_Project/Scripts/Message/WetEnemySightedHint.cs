using UnityEngine;

/// <summary>
/// 水の属性状態になっている敵に初めて見つかったとき、IHone のヒントを一度だけ表示する。
/// 他のメッセージを上書きしないよう、表示中は出さず、
/// 直前のメッセージが終わってから一定秒数空いている場合にだけ表示する。
/// シーンへの配置は不要で、起動時に自身を生成して常駐する（<see cref="FirstComboHint"/> と同じ方式）。
/// </summary>
[DisallowMultipleComponent]
public sealed class WetEnemySightedHint : MonoBehaviour
{
    private static WetEnemySightedHint _instance;

    // セッション中に一度表示したら二度と出さない。リスポーンやシーン移動でも復活させない。
    private static bool _hasShown;

    [Header("Hint")]
    [TextArea(2, 4)]
    [SerializeField] private string _message =
        "水に濡れて点滅しているモンスターが\nいるね…\nどうにか電撃を浴びせられないかな？";

    // 0 なら IhoneHintSettings の共通デフォルト秒数を使う。
    [SerializeField, Min(0f)] private float _displayDuration;

    // 未設定なら IhoneHintSettings の共通キャラ画像が使われる。
    [SerializeField] private Texture2D _characterImageOverride;

    [Header("Timing")]
    // 直前のメッセージが終わってからこの秒数以上空いていないと表示しない。
    [SerializeField, Min(0f)] private float _requiredIdleSeconds = 6f;

    // 見つかった時点で条件を満たしていない場合に、条件が整うのを待つ猶予。
    // ここを過ぎたら一旦諦め、次に水属性の敵へ見つかったときに再挑戦する。
    // （待ち続けると、状況と関係ないタイミングで急に表示されてしまうため。）
    [SerializeField, Min(0f)] private float _pendingTimeoutSeconds = 12f;

    // 表示待ちかどうかと、その期限（Time.unscaledTime 基準）。
    private bool _isPending;
    private float _pendingExpireTime;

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

        new GameObject(nameof(WetEnemySightedHint))
            .AddComponent<WetEnemySightedHint>();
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
        EnemySightSurpriseVFX.TrackingPlayerChanged +=
            HandleTrackingPlayerChanged;
    }

    private void OnDisable()
    {
        EnemySightSurpriseVFX.TrackingPlayerChanged -=
            HandleTrackingPlayerChanged;
        _isPending = false;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 敵がプレイヤーの追跡を開始／終了したときの通知。開始（isTracking = true）だけを拾う。
    /// </summary>
    private void HandleTrackingPlayerChanged(
        EnemySightSurpriseVFX vfx,
        bool isTracking)
    {
        if (_hasShown || _isPending || !isTracking || vfx == null)
        {
            return;
        }

        if (!IsWetEnemy(vfx))
        {
            return;
        }

        // 見つかった瞬間に出せるとは限らないため、まず予約してから Update で条件を待つ。
        _isPending = true;
        _pendingExpireTime = Time.unscaledTime + _pendingTimeoutSeconds;
    }

    /// <summary>
    /// 通知元の敵が、水の属性状態かどうかを返す。
    /// EnemySightSurpriseVFX は EnemyController と同じ GameObject に付く前提。
    /// </summary>
    private static bool IsWetEnemy(EnemySightSurpriseVFX vfx)
    {
        EnemyElementStatus status =
            vfx.GetComponent<EnemyElementStatus>();

        return status != null && status.IsWaterStatus;
    }

    private void Update()
    {
        if (!_isPending)
        {
            return;
        }

        if (_hasShown || Time.unscaledTime > _pendingExpireTime)
        {
            _isPending = false;
            return;
        }

        if (!IhoneHint.TryShowWhenIdle(
                _message,
                _requiredIdleSeconds,
                _displayDuration,
                _characterImageOverride))
        {
            // 他のメッセージが出ている、または間隔が足りない。猶予内なら次のフレームで再挑戦する。
            return;
        }

        _hasShown = true;
        _isPending = false;
    }
}
