using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 水の属性状態になっている敵に見つかっているとき、IHone のヒントを一度だけ表示する。
/// 「見つかった瞬間」ではなく「水属性状態の敵に追跡されている」状態を条件にするため、
/// 先に見つかっていた敵が後から水属性になった場合にも表示できる。
/// 他のメッセージを上書きしないよう、表示中は出さず、
/// 直前のメッセージが終わってから一定秒数空いている場合にだけ表示する。
/// シーンへの配置は不要で、起動時に自身を生成して常駐する（<see cref="FirstComboHint"/> と同じ方式）。
/// </summary>
[DisallowMultipleComponent]
public sealed class WetEnemySightedHint : MonoBehaviour
{
    /// <summary>
    /// 追跡中の敵1体分の参照。属性状態は追跡開始時に一度だけ解決してキャッシュし、
    /// 毎フレームの判定で GetComponent を呼ばないようにする。
    /// </summary>
    private readonly struct TrackedEnemy
    {
        public TrackedEnemy(
            EnemySightSurpriseVFX sight,
            EnemyElementStatus status)
        {
            Sight = sight;
            Status = status;
        }

        public EnemySightSurpriseVFX Sight { get; }
        public EnemyElementStatus Status { get; }

        /// <summary>破棄されておらず、まだプレイヤーを追跡しているか。</summary>
        public bool IsAlive => Sight != null && Sight.IsTrackingPlayer;

        /// <summary>追跡中かつ、水の属性状態になっているか。</summary>
        public bool IsWetAndTracking =>
            IsAlive && Status != null && Status.IsWaterStatus;
    }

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
    // 「水属性状態の敵に追跡されている」が成立してから、この秒数は表示を待つ。
    // 敵ごとの発見ヒント（EnemyEventHint）は発見から数秒遅れて出るため、
    // その猶予より長く取っておかないと、こちらが先に割り込んでしまう。
    [SerializeField, Min(0f)] private float _showDelaySeconds = 5f;

    // 直前のメッセージが終わってからこの秒数以上空いていないと表示しない。
    [SerializeField, Min(0f)] private float _requiredIdleSeconds = 6f;

    // 追跡中の敵。TrackingPlayerChanged の通知で出入りを管理する。
    private readonly List<TrackedEnemy> _trackedEnemies = new List<TrackedEnemy>();

    // 「水属性状態の敵に追跡されている」が成立し始めた時刻（Time.unscaledTime 基準）。
    // 成立していない間は負の値にして、猶予を測り直せるようにする。
    private float _wetTrackingStartTime = -1f;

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
        _trackedEnemies.Clear();
        _wetTrackingStartTime = -1f;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 敵がプレイヤーの追跡を開始／終了したときの通知。追跡中の一覧へ反映する。
    /// 属性状態はこの時点で解決しておき、判定側では読み取るだけにする。
    /// </summary>
    private void HandleTrackingPlayerChanged(
        EnemySightSurpriseVFX sight,
        bool isTracking)
    {
        if (_hasShown || sight == null)
        {
            return;
        }

        RemoveTrackedEnemy(sight);

        if (!isTracking)
        {
            return;
        }

        // EnemySightSurpriseVFX は EnemyController と同じ GameObject に付く前提。
        _trackedEnemies.Add(
            new TrackedEnemy(
                sight,
                sight.GetComponent<EnemyElementStatus>()));
    }

    private void RemoveTrackedEnemy(EnemySightSurpriseVFX sight)
    {
        for (int i = _trackedEnemies.Count - 1; i >= 0; i--)
        {
            if (_trackedEnemies[i].Sight == sight)
            {
                _trackedEnemies.RemoveAt(i);
            }
        }
    }

    private void Update()
    {
        if (_hasShown)
        {
            return;
        }

        if (!HasWetTrackingEnemy())
        {
            // 見失った・属性が切れた場合は猶予を測り直す。
            _wetTrackingStartTime = -1f;
            return;
        }

        if (_wetTrackingStartTime < 0f)
        {
            _wetTrackingStartTime = Time.unscaledTime;
        }

        // 敵ごとの発見ヒントが先に出るのを待つ。
        if (Time.unscaledTime - _wetTrackingStartTime < _showDelaySeconds)
        {
            return;
        }

        if (!IhoneHint.TryShowWhenIdle(
                _message,
                _requiredIdleSeconds,
                _displayDuration,
                _characterImageOverride))
        {
            // 他のメッセージが出ている、または間隔が足りない。
            // 追跡され続けている限り条件は生きているので、次のフレームで再挑戦する。
            return;
        }

        _hasShown = true;
        _trackedEnemies.Clear();
    }

    /// <summary>
    /// 水の属性状態の敵に追跡されているかを返す。
    /// 破棄済み・追跡をやめた敵はここで一覧から取り除く。
    /// </summary>
    private bool HasWetTrackingEnemy()
    {
        bool hasWetEnemy = false;

        for (int i = _trackedEnemies.Count - 1; i >= 0; i--)
        {
            TrackedEnemy tracked = _trackedEnemies[i];

            if (!tracked.IsAlive)
            {
                _trackedEnemies.RemoveAt(i);
                continue;
            }

            if (tracked.IsWetAndTracking)
            {
                hasWetEnemy = true;
            }
        }

        return hasWetEnemy;
    }
}
