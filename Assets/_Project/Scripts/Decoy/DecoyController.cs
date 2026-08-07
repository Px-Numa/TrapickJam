using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// デコイ（おとり人形）のランタイムロジック。
/// プレイヤーの目の前に生成され、近くの敵の標的をプレイヤーから自身へ逸らす役割を持つ。
/// 耐久は「寿命（一定秒数で必ず消滅）」の一本制で、敵の突進を被弾するたびに
/// 残り寿命が一定秒数減り、消滅が早まる（HP制は廃止済み）。
/// 被弾後は一定時間の無敵（ビジュアル点滅付き）となり、連続ヒットを防ぐ
/// （PlayerHealth の無敵・点滅実装と同じ流儀）。
///
/// 敵側（EnemyController）からは静的レジストリ経由で最寄りのデコイを引けるようにし、
/// 敵とデコイを疎結合に保つ（GameplayLock や ComboTracker.OnAnyComboChanged と同じ静的流儀）。
/// 突進ダメージは IChargeDamageable.OnChargeHit() を通じて受ける。
/// </summary>
// 押し出し（RigidbodyPushUtil 経由）で滑らせるため Rigidbody も必須にする。
// Collider はトリガー無しの当たり判定、Rigidbody は押し出し対象としての物理挙動に使う。
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class DecoyController : MonoBehaviour, IChargeDamageable
{
    [Header("Progress Gauge")]
    [SerializeField] private CircularProgressGauge _lifetimeGaugePrefab;
    [SerializeField] private Transform _lifetimeGaugeTarget;
    [SerializeField] private CircularProgressGaugeStyle _lifetimeGaugeStyle = CircularProgressGaugeStyle.DecoyLifetime();

    private CircularProgressGauge _lifetimeGauge;

    // 現在シーン上に存在する全デコイ。敵が最寄りデコイを探すために参照する。
    // OnEnable で登録し、OnDisable で解除することで常に「生存中」のものだけが残る。
    private static readonly List<DecoyController> ActiveDecoys = new List<DecoyController>();

    [Header("Enemy Attraction")]
    [SerializeField, Min(0f), Tooltip("敵がこのデコイを新しく感知できる水平半径")]
    private float _attractionRadius = 16f;
    [SerializeField, Min(0f), Tooltip("感知後に追跡を解除しにくくするため、感知半径へ加える距離")]
    private float _releaseRadiusMargin = 2f;
    [SerializeField, Min(0f), Tooltip("壁で見失ってからデコイ追跡を解除するまでの秒数")]
    private float _lostSightGraceTime = 0.75f;
    [SerializeField, Tooltip("敵とデコイの間を遮るレイヤー")]
    private LayerMask _obstacleLayerMask = 1 << 3;

    [Header("耐久")]
    // 寿命（秒）。被弾の有無に関わらず、この時間が経過したら必ず消滅する。
    [SerializeField, Min(0.1f)] private float _lifetime = 8.0f;
    // 敵の突進を1回被弾するごとに残り寿命から差し引く秒数。被弾するほど消滅が早まる。
    [SerializeField, Min(0f)] private float _lifetimePenaltyPerHit = 2.0f;

    [Header("無敵時間")]
    // 被弾後の無敵時間（秒）。この間は追加の被弾（OnChargeHit）を受け付けない（連続ヒット防止）。
    [SerializeField, Min(0f)] private float _invincibleDuration = 1.0f;
    // 無敵中の点滅でビジュアルの表示/非表示を切り替える間隔（秒）。
    [SerializeField, Min(0.02f)] private float _blinkInterval = 0.1f;

    [Header("参照")]
    // 点滅対象のビジュアルルート。未割当の場合は自身の Transform にフォールバックする
    // （デコイは配下の全 Renderer がビジュアルのため、プレハブ側での割当は必須ではない）。
    [SerializeField] private Transform _visualRoot;

    // 残り寿命（秒）。Update で減算し、0以下で破壊。
    private float _remainingLifetime;
    // 多重破壊（被弾と寿命切れが同フレームに重なる等）を防ぐためのフラグ。
    private bool _isDestroyed;
    // 無敵中フラグ。無敵中の OnChargeHit は無効化される。
    private bool _isInvincible;
    // 点滅対象の Renderer 群。Awake で配下からキャッシュする（ホットパスでの GetComponent 回避）。
    private Renderer[] _visualRenderers;
    // 実行中の無敵コルーチン。被弾が重なった場合の再開始制御に使う。
    private Coroutine _invincibleCoroutine;
    // 点滅間隔の WaitForSeconds キャッシュ（毎回 new しない）。
    private WaitForSeconds _blinkWait;
    private Collider _bodyCollider;

    public float AttractionRadius => Mathf.Max(0f, _attractionRadius);
    public float ReleaseRadius => AttractionRadius + Mathf.Max(0f, _releaseRadiusMargin);
    public float LostSightGraceTime => Mathf.Max(0f, _lostSightGraceTime);
    public float RemainingLifetime => Mathf.Max(0f, _remainingLifetime);

    // 消滅時に発火（スポナー側のクールダウン開始や演出に使う）。
    public event Action OnDied;

    private void Awake()
    {
        _remainingLifetime = _lifetime;
        _blinkWait = new WaitForSeconds(_blinkInterval);
        _bodyCollider = GetComponent<Collider>();

        // 点滅対象の Renderer をキャッシュする。ビジュアルはネストされたモデルプレハブ内にあるため、
        // 非アクティブ含め配下から全取得しておく（マテリアル構成に依存しない enabled トグル方式）。
        Transform visualRoot = _visualRoot != null ? _visualRoot : transform;
        _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
    }

    private void OnEnable()
    {
        // 生存中のデコイとして登録する。
        ActiveDecoys.Add(this);
    }

    private void Start()
    {
        StartLifetimeGauge();
    }

    private void OnDisable()
    {
        // 破棄・非アクティブ化されたら登録から外す（敵が消えたデコイを標的にしないように）。
        ActiveDecoys.Remove(this);

        // 点滅の途中で無効化された場合に備え、コルーチンを止めてビジュアルを復帰させる。
        if (_invincibleCoroutine != null)
        {
            StopCoroutine(_invincibleCoroutine);
            _invincibleCoroutine = null;
        }

        SetVisualVisible(true);
        _isInvincible = false;
    }

    private void Update()
    {
        // ゲームプレイがロックされている間（会話中など）は寿命を進めない。
        if (GameplayLock.IsLocked)
        {
            return;
        }

        _remainingLifetime -= Time.deltaTime;
        UpdateLifetimeGauge();

        if (_remainingLifetime <= 0f)
        {
            CompleteLifetimeGauge();
            DestroySelf();
        }
    }

    /// <summary>
    /// 残り寿命を指定秒数だけ減らす。0以下になったらその場で消滅する。
    /// 被弾ペナルティのほか、外部から寿命を縮めたい場面でも使える汎用窓口。
    /// </summary>
    /// <param name="seconds">差し引く秒数（0以下は無視）</param>
    public void ReduceRemainingLifetime(float seconds)
    {
        if (_isDestroyed || seconds <= 0f)
        {
            return;
        }

        _remainingLifetime = Mathf.Max(0f, _remainingLifetime - seconds);
        UpdateLifetimeGauge();
        _lifetimeGauge?.PlayImpact();

        if (_remainingLifetime <= 0f)
        {
            CompleteLifetimeGauge();
            DestroySelf();
        }
    }

    public void RestoreCheckpointLifetime(float remainingLifetime)
    {
        _isDestroyed = false;
        _remainingLifetime = Mathf.Clamp(
            remainingLifetime,
            0.01f,
            _lifetime);
        UpdateLifetimeGauge();
    }

    /// <summary>
    /// 突進が命中したときに呼ばれる（IChargeDamageable）。
    /// 残り寿命を _lifetimePenaltyPerHit 秒だけ減らし、消滅を早める（0以下で即消滅）。
    /// 無敵中の被弾は無効。被弾して生き残った場合は無敵時間（点滅付き）を開始する。
    /// </summary>
    public void OnChargeHit()
    {
        if (_isDestroyed || _isInvincible)
        {
            return;
        }

        ReduceRemainingLifetime(_lifetimePenaltyPerHit);

        // 寿命が尽きて消滅した場合は無敵を開始しない。
        if (_isDestroyed)
        {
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
    /// 無敵時間の進行と点滅演出。_blinkInterval ごとにビジュアルの表示を切り替え、
    /// _invincibleDuration 経過後に表示を復帰して無敵を解除する（PlayerHealth と同じ方式）。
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
        // Awake 前（未キャッシュ）に OnDisable などから呼ばれた場合に備えた null ガード。
        if (_visualRenderers == null)
        {
            return;
        }

        for (int i = 0; i < _visualRenderers.Length; i++)
        {
            if (_visualRenderers[i] != null)
            {
                _visualRenderers[i].enabled = isVisible;
            }
        }
    }

    // 消滅処理。OnDied を発火してから GameObject を破棄する。
    private void DestroySelf()
    {
        if (_isDestroyed)
        {
            return;
        }

        _isDestroyed = true;
        OnDied?.Invoke();
        CancelLifetimeGauge();
        Destroy(gameObject);
    }

    private void StartLifetimeGauge()
    {
        Transform target = _lifetimeGaugeTarget != null ? _lifetimeGaugeTarget : transform;
        _lifetimeGaugeStyle.EnsureMinimumVisibility(1.05f, 88f);
        _lifetimeGauge = CircularProgressGauge.Create(target, _lifetimeGaugeStyle, _lifetimeGaugePrefab);
        UpdateLifetimeGauge();
    }

    private void UpdateLifetimeGauge()
    {
        _lifetimeGauge?.SetRemaining(_remainingLifetime, _lifetime);
    }

    private void CompleteLifetimeGauge()
    {
        if (_lifetimeGauge == null)
        {
            return;
        }

        _lifetimeGauge.Complete();
        _lifetimeGauge = null;
    }

    private void CancelLifetimeGauge()
    {
        if (_lifetimeGauge == null)
        {
            return;
        }

        _lifetimeGauge.Cancel();
        _lifetimeGauge = null;
    }

    private void OnDestroy()
    {
        if (_lifetimeGauge != null)
        {
            _lifetimeGauge.HideImmediate();
            _lifetimeGauge = null;
        }
    }

    /// <summary>
    /// 指定位置から各デコイ固有の感知半径内にあり、遮蔽物越しでない最寄りのデコイを返す。
    /// </summary>
    /// <param name="position">探索の中心（敵の位置を想定）</param>
    public static DecoyController GetNearestDetectable(Vector3 position)
    {
        DecoyController nearest = null;
        float nearestDistanceSqr = float.PositiveInfinity;

        // 毎フレーム敵ごとに呼ばれるホットパスのため、LINQ を使わず for で回す。
        for (int i = 0; i < ActiveDecoys.Count; i++)
        {
            DecoyController decoy = ActiveDecoys[i];

            if (decoy == null)
            {
                continue;
            }

            // 高さの差は無視し、水平距離（XZ平面）で比較する。
            Vector3 toDecoy = decoy.transform.position - position;
            toDecoy.y = 0f;
            float distanceSqr = toDecoy.sqrMagnitude;

            float attractionRadius = decoy.AttractionRadius;
            if (distanceSqr <= attractionRadius * attractionRadius
                && distanceSqr <= nearestDistanceSqr
                && decoy.HasLineOfSightFrom(position))
            {
                nearestDistanceSqr = distanceSqr;
                nearest = decoy;
            }
        }

        return nearest;
    }

    public bool IsWithinReleaseRange(Vector3 position)
    {
        Vector3 toDecoy = transform.position - position;
        toDecoy.y = 0f;
        float releaseRadius = ReleaseRadius;
        return toDecoy.sqrMagnitude <= releaseRadius * releaseRadius;
    }

    public bool HasLineOfSightFrom(Vector3 observerPosition)
    {
        Vector3 targetPosition = _bodyCollider != null
            ? _bodyCollider.bounds.center
            : transform.position + Vector3.up;

        return !Physics.Linecast(
            observerPosition,
            targetPosition,
            _obstacleLayerMask,
            QueryTriggerInteraction.Ignore);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.1f, 0.85f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, AttractionRadius);

        Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, ReleaseRadius);
    }
}
