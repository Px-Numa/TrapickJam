using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 指定した敵に特定の出来事が起きたとき、必要なら少し間を置いて IHone のヒントを表示する。
/// 出来事ごとに文面を変えたい場合は、同じ GameObject に複数付けて種別を分ける。
/// </summary>
public sealed class EnemyEventHint : MonoBehaviour
{
    /// <summary>
    /// ヒントを出すきっかけの種類。
    /// </summary>
    public enum TriggerType
    {
        // 敵がプレイヤーを見つけた（頭上に「！」が出た）とき。
        PlayerDetected,
        // 敵がプレイヤーの設置したトラップでダメージを受けたとき。
        TrapDamaged
    }

    [Header("Trigger")]
    [SerializeField] private TriggerType _trigger = TriggerType.PlayerDetected;
    // このいずれかで出来事が起きたらヒントを予約する。
    [SerializeField] private EnemyController[] _watchedEnemies;

    [Header("Hint")]
    [TextArea(2, 4)]
    [SerializeField] private string _message;
    // きっかけからヒントを出すまでの待ち時間。0 なら即座に表示する。
    [SerializeField, Min(0f)] private float _delaySeconds;
    // 0 なら IhoneHintSettings の共通デフォルト秒数を使う。
    [SerializeField, Min(0f)] private float _displayDuration;
    // 未設定なら IhoneHintSettings の共通キャラ画像が使われる。
    [SerializeField] private Texture2D _characterImageOverride;
    [SerializeField] private bool _showOnce = true;

    // 通知のたびに配列を走査しないよう、監視対象を集合にして持っておく。
    private readonly HashSet<EnemyController> _watchedEnemySet =
        new HashSet<EnemyController>();
    private WaitForSeconds _delayWait;
    private Coroutine _hintRoutine;
    private bool _hasShown;

    private void Awake()
    {
        CacheWatchedEnemies();

        // コルーチン内で毎回 new しないよう、待機オブジェクトを先に作っておく。
        if (_delaySeconds > 0f)
        {
            _delayWait = new WaitForSeconds(_delaySeconds);
        }
    }

    private void OnEnable()
    {
        if (_trigger == TriggerType.PlayerDetected)
        {
            EnemySightSurpriseVFX.TrackingPlayerChanged +=
                HandleTrackingPlayerChanged;
            return;
        }

        SetTrapDamageSubscription(true);
    }

    private void OnDisable()
    {
        EnemySightSurpriseVFX.TrackingPlayerChanged -=
            HandleTrackingPlayerChanged;
        SetTrapDamageSubscription(false);
        StopHintRoutine();
    }

    private void CacheWatchedEnemies()
    {
        _watchedEnemySet.Clear();

        if (_watchedEnemies == null)
        {
            return;
        }

        foreach (EnemyController enemy in _watchedEnemies)
        {
            if (enemy != null)
            {
                _watchedEnemySet.Add(enemy);
            }
        }
    }

    /// <summary>
    /// 監視対象のトラップ被弾通知を購読／解除する。
    /// OnTrapDamaged は「プレイヤーが設置したトラップ由来かつ生存中」のときだけ発火するため、
    /// スパイクなどトラップ以外のダメージや、初期化時の通知では反応しない。
    /// </summary>
    private void SetTrapDamageSubscription(bool subscribe)
    {
        foreach (EnemyController enemy in _watchedEnemySet)
        {
            if (enemy == null)
            {
                continue;
            }

            // 二重購読を避けるため、購読前に必ず解除しておく。
            enemy.OnTrapDamaged -= HandleWatchedEnemyTriggered;

            if (subscribe)
            {
                enemy.OnTrapDamaged += HandleWatchedEnemyTriggered;
            }
        }
    }

    /// <summary>
    /// 敵がプレイヤーの追跡を開始／終了したときの通知。開始（isTracking = true）だけを拾う。
    /// </summary>
    private void HandleTrackingPlayerChanged(
        EnemySightSurpriseVFX vfx,
        bool isTracking)
    {
        if (!isTracking || vfx == null || !IsWatchedEnemy(vfx))
        {
            return;
        }

        HandleWatchedEnemyTriggered();
    }

    private bool IsWatchedEnemy(EnemySightSurpriseVFX vfx)
    {
        // EnemySightSurpriseVFX は EnemyController と同じGameObjectに付く前提。
        EnemyController enemy = vfx.GetComponent<EnemyController>();

        return enemy != null && _watchedEnemySet.Contains(enemy);
    }

    private void HandleWatchedEnemyTriggered()
    {
        if (_hintRoutine != null ||
            (_showOnce && _hasShown) ||
            string.IsNullOrWhiteSpace(_message))
        {
            return;
        }

        _hintRoutine = StartCoroutine(ShowHintAfterDelayAsync());
    }

    private IEnumerator ShowHintAfterDelayAsync()
    {
        if (_delayWait != null)
        {
            yield return _delayWait;
        }

        if (_displayDuration > 0f)
        {
            IhoneHint.Show(
                _message,
                _displayDuration,
                _characterImageOverride);
        }
        else
        {
            IhoneHint.Show(_message, _characterImageOverride);
        }

        _hasShown = true;
        _hintRoutine = null;
    }

    private void StopHintRoutine()
    {
        if (_hintRoutine == null)
        {
            return;
        }

        StopCoroutine(_hintRoutine);
        _hintRoutine = null;
    }
}
