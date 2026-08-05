using System;
using System.Collections;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

/// <summary>
/// プレイヤーの体力（HP）を管理するランタイムロジック。
/// 敵の突進被弾（IChargeDamageable.OnChargeHit）でダメージを受け、
/// 被弾後は一定時間の無敵（ビジュアル点滅付き）となり、HP が 0 になるとタイトルへ戻る。
///
/// HP の公開形（MaxHp / CurrentHp / HpRatio / イベント）は
/// EnemyController・DecoyController の HP 実装と同じ流儀に揃えている。
/// UI（HeartDisplay など）は OnHealthChanged を購読して差分更新する想定。
/// </summary>
public class PlayerHealth : MonoBehaviour, IChargeDamageable
{
    [Header("体力")]
    // 最大HP。ハート10個 × 半ハート単位（1ハート=2HP）で 20 を既定とする。
    [SerializeField, Min(1)] private int _maxHp = 20;
    // 敵の突進が1回命中したときに受けるダメージ量（2 = ハート1個分）。
    // OnChargeHit() は引数を持たないため、ダメージ量は受け手側（ここ）で決める。
    [SerializeField, Min(1)] private int _chargeContactDamage = 2;

    [Header("無敵時間")]
    // 被弾後の無敵時間（秒）。この間は追加ダメージを受け付けない（連続ヒット防止）。
    [SerializeField, Min(0f)] private float _invincibleDuration = 1.0f;
    // 無敵中の点滅でビジュアルの表示/非表示を切り替える間隔（秒）。
    [SerializeField, Min(0.02f)] private float _blinkInterval = 0.1f;

#if UNITY_EDITOR
    [Header("デバッグ（エディター専用）")]
    // Jキー押下時に受けるテスト用ダメージ量（1 = 半ハート分）。
    [SerializeField, Min(1)] private int _debugKeyDamage = 1;
#endif

    [Header("参照")]
    // プレイヤーのビジュアルルート（子の Visual オブジェクト）。
    // 点滅演出はこの配下の全 Renderer の enabled をトグルして行う。
    [SerializeField] private Transform _visualRoot;
    // 被弾アニメ＋操作ロックを再生する既存コンポーネント（同一 GameObject 上のものを割当）。
    // 未割当でも HP 処理自体は動作する（演出のみスキップ）。
    [SerializeField] private PlayerDamageReaction _damageReaction;

    // 現在HP。0以下で死亡。
    private int _currentHp;
    // 死亡済みフラグ。死亡処理の多重実行を防ぐ。
    private bool _isDead;
    // 無敵中フラグ。無敵中の TakeDamage は無効化される。
    private bool _isInvincible;
    // 点滅対象の Renderer 群。Awake で _visualRoot 配下からキャッシュする（ホットパスでの GetComponent 回避）。
    private Renderer[] _visualRenderers;
    // 実行中の無敵コルーチン。被弾が重なった場合の再開始制御に使う。
    private Coroutine _invincibleCoroutine;
    // 点滅間隔の WaitForSeconds キャッシュ（毎回 new しない）。
    private WaitForSeconds _blinkWait;
    // 死亡時に取得するゲームプレイロックのトークン。
    // GameplayLock はシーンロードでリセットされないため、OnDestroy で必ず解放する。
    private IDisposable _deathLock;

    // 最大HP（UI がハート個数を算出するために公開）。
    public int MaxHp => _maxHp;
    // 現在HP（UI が満/半/空の表示を算出するために公開）。
    public int CurrentHp => _currentHp;
    // 現在HPの割合（0〜1）。EnemyController.HpRatio と同じ公開形（0除算ガード付き）。
    public float HpRatio => _maxHp > 0 ? Mathf.Clamp01((float)_currentHp / _maxHp) : 0f;

    // HP が変動したときに発火（ハートUIの差分更新などに使う）。回復など被弾以外の変動でも発火する。
    public event Action OnHealthChanged;
    // 実際にダメージを受けたときのみ発火（被弾演出専用。EnemyController/DecoyController と同じ公開形）。
    // OnHealthChanged の後に発火するため、購読側は更新済みの表示状態に対して演出をかけられる。
    public event Action OnDamaged;
    // 死亡時に発火（演出やスコア処理などの拡張ポイント）。
    public event Action OnDied;

    private void Awake()
    {
        _currentHp = _maxHp;
        _blinkWait = new WaitForSeconds(_blinkInterval);

        // 点滅対象の Renderer をキャッシュする。ビジュアルはネストされたモデルプレハブ内にあるため、
        // 非アクティブ含め配下から全取得しておく（マテリアル構成に依存しない enabled トグル方式）。
        if (_visualRoot != null)
        {
            _visualRenderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
        }
        else
        {
            _visualRenderers = Array.Empty<Renderer>();
            Debug.LogWarning("PlayerHealth: _visualRoot が未割当のため、無敵中の点滅演出は行われません。");
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        // テスト用：Jキーを押したら _debugKeyDamage 分のダメージを受ける（エディタ専用。既定1=半ハート）。
        // 既存の Hキー（PlayerDamageReaction のアニメのみ再生）とは独立したデバッグ入力。
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null && keyboard.jKey.wasPressedThisFrame)
        {
            TakeDamage(_debugKeyDamage);
        }
        if (keyboard != null && keyboard.kKey.wasPressedThisFrame)
        {
            TakeDamage(1000); //即死
        }
    }
#endif

    /// <summary>
    /// 敵の突進が命中したときに EnemyController から呼ばれる（IChargeDamageable）。
    /// </summary>
    public void OnChargeHit()
    {
        TakeDamage(_chargeContactDamage);
    }

    /// <summary>
    /// 指定量のダメージを受ける。死亡中・無敵中・非正値のダメージは無効。
    /// 被弾時は被弾アニメ（PlayerDamageReaction）と無敵時間（点滅付き）を開始し、
    /// HP が 0 になったら死亡処理へ移行する。
    /// </summary>
    /// <param name="amount">ダメージ量（正の値）</param>
    public void TakeDamage(int amount)
    {
        if (_isDead || _isInvincible || amount <= 0)
        {
            return;
        }

        _currentHp = Mathf.Max(0, _currentHp - amount);

        // 被弾は高頻度で起こり得るため、ログはエディター・開発ビルドのみに絞る（リリースビルドでのスパム防止）。
        if (Debug.isDebugBuild)
        {
            Debug.Log($"プレイヤーが {amount} ダメージを受けた（残りHP: {_currentHp}/{_maxHp}）");
        }

        OnHealthChanged?.Invoke();

        // 被弾専用イベント（ハートUIの振動などの演出用）。表示更新（OnHealthChanged）の後に発火する。
        OnDamaged?.Invoke();

        // 被弾アニメ＋短時間の操作ロック（既存演出）を再生する。
        _damageReaction?.PlayGettingHit();

        if (_currentHp <= 0)
        {
            Die();
            return;
        }

        // 無敵時間を開始する。既に無敵中に到達することは無い（先頭ガードで弾かれる）が、
        // 念のため実行中コルーチンがあれば止めてビジュアルを復帰させてから再開始する。
        if (_invincibleCoroutine != null)
        {
            StopCoroutine(_invincibleCoroutine);
            SetVisualVisible(true);
        }

        _invincibleCoroutine = StartCoroutine(InvincibleRoutine());
    }

    /// <summary>
    /// HPを最大値まで回復し、HP表示の更新イベントを発火する。
    /// 死亡後、または既に全回復している場合は何もしない。
    /// </summary>
    public void RestoreFullHealth()
    {
        if (_isDead || _currentHp >= _maxHp)
        {
            return;
        }

        _currentHp = _maxHp;
        OnHealthChanged?.Invoke();
    }

    /// <summary>
    /// 無敵時間の進行と点滅演出。_blinkInterval ごとにビジュアルの表示を切り替え、
    /// _invincibleDuration 経過後に表示を復帰して無敵を解除する。
    /// </summary>
    private IEnumerator InvincibleRoutine()
    {
        _isInvincible = true;

        float elapsedTime = 0f;
        bool isVisible = true;

        while (elapsedTime < _invincibleDuration)
        {
            // 表示/非表示をトグルして点滅させる。
            isVisible = !isVisible;
            SetVisualVisible(isVisible);

            yield return _blinkWait;
            elapsedTime += _blinkInterval;
        }

        // 無敵終了時は必ず表示状態へ復帰させる。
        SetVisualVisible(true);
        _isInvincible = false;
        _invincibleCoroutine = null;
    }

    // キャッシュ済みの全 Renderer の表示状態をまとめて切り替える。
    private void SetVisualVisible(bool isVisible)
    {
        for (int i = 0; i < _visualRenderers.Length; i++)
        {
            if (_visualRenderers[i] != null)
            {
                _visualRenderers[i].enabled = isVisible;
            }
        }
    }

    /// <summary>
    /// 死亡処理。OnDied を発火し、操作・敵AIをロックしたうえでタイトルへ遷移する。
    /// </summary>
    private void Die()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        Debug.Log("プレイヤーが死亡した。タイトルへ戻る。");

        OnDied?.Invoke();
        MessageManager.Instance?.HideAllHints();

        // シーン単体再生などで SceneController が存在しない場合は警告のみ出して遷移しない。
        // その場合はロックも取得しない（遷移が起きないため解放機会がなく、ロックが残り続けるのを防ぐ）。
        if (SceneController.Instance != null)
        {

            SceneController.Instance.GoTo(SceneType.Gameover);

        }
        else
        {
            Debug.LogWarning("PlayerHealth: SceneController が見つからないため、タイトルへ遷移できません。");
        }
    }

    private void OnDisable()
    {
        // 点滅の途中で無効化された場合に備え、コルーチンを止めてビジュアルを復帰させる。
        if (_invincibleCoroutine != null)
        {
            StopCoroutine(_invincibleCoroutine);
            _invincibleCoroutine = null;
        }

        SetVisualVisible(true);
        _isInvincible = false;
    }

    private void OnDestroy()
    {
        // シーン遷移でプレイヤーが破棄される際、死亡時に取得したロックを必ず解放する
        // （解放しないとロックカウントが残り、次のプレイでゲームが動かなくなる）。
        _deathLock?.Dispose();
        _deathLock = null;
    }
}
