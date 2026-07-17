using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// デコイ（おとり人形）のランタイムロジック。
/// プレイヤーの目の前に生成され、近くの敵の標的をプレイヤーから自身へ逸らす役割を持つ。
/// 耐久は「HP（敵の突進被弾で減少）」と「寿命（一定秒数で必ず消滅）」の両方を備える。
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

    [Header("耐久")]
    // 最大HP。敵の突進が1回当たるごとに1減り、0で破壊される。
    [SerializeField, Min(1)] private int _maxHp = 3;
    // 寿命（秒）。被弾の有無に関わらず、この時間が経過したら必ず消滅する。
    [SerializeField, Min(0.1f)] private float _lifetime = 8.0f;

    // 残りHP。0以下で破壊。
    private int _currentHp;
    // 残り寿命（秒）。Update で減算し、0以下で破壊。
    private float _remainingLifetime;
    // 多重破壊（被弾と寿命切れが同フレームに重なる等）を防ぐためのフラグ。
    private bool _isDestroyed;

    // 現在HPの割合（0〜1）。HPバーなどの表示に使う。EnemyController.HpRatio と同じ公開形。
    public float HpRatio => _maxHp > 0 ? Mathf.Clamp01((float)_currentHp / _maxHp) : 0f;

    // 被弾時に発火（HP表示の更新などに使う）。
    public event Action OnDamaged;
    // 消滅時に発火（スポナー側のクールダウン開始や演出に使う）。
    public event Action OnDied;

    private void Awake()
    {
        _currentHp = _maxHp;
        _remainingLifetime = _lifetime;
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

    /// <summary>
    /// 突進が命中したときに呼ばれる（IChargeDamageable）。HPを1減らし、0で破壊する。
    /// </summary>
    public void OnChargeHit()
    {
        if (_isDestroyed)
        {
            return;
        }

        _currentHp--;
        OnDamaged?.Invoke();

        if (_currentHp <= 0)
        {
            DestroySelf();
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
    /// 指定位置から maxRange 以内にある最寄りの生存デコイを返す。範囲内に無ければ null。
    /// 敵（EnemyController）が「検知範囲内にデコイがあればそれを優先標的にする」ために使う。
    /// </summary>
    /// <param name="position">探索の中心（敵の位置を想定）</param>
    /// <param name="maxRange">探索半径（敵の検知範囲を想定）。水平距離で判定する。</param>
    public static DecoyController GetNearestActive(Vector3 position, float maxRange)
    {
        DecoyController nearest = null;
        float nearestDistanceSqr = maxRange * maxRange;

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

            if (distanceSqr <= nearestDistanceSqr)
            {
                nearestDistanceSqr = distanceSqr;
                nearest = decoy;
            }
        }

        return nearest;
    }
}
