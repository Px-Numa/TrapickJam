using System.Collections;
using UnityEngine;

/// <summary>
/// 「炎上」反応の実行体（ランタイムロジック層）。
/// 反応発生時に敵へ動的に付与され、発動瞬間の大炎エフェクト・固定バーストダメージ・
/// 継続の燃焼オーラ・毎秒の固定 DoT を進行させる。効果終了で自身を破棄する。
/// </summary>
public sealed class EnemyBurningEffect : MonoBehaviour
{
    private EnemyController _enemy;
    private int _burstDamage;
    private int _dotPerTick;
    private int _tickCount;
    private float _tickInterval;
    private GameObject _burstVfxPrefab;
    private GameObject _auraVfxPrefab;
    private float _vfxScale;
    private FeedbackCue _igniteFeedback;
    private FeedbackCue _burnTickFeedback;
    // この炎上を引き起こした元の攻撃がプレイヤー設置トラップ由来か。
    // 発動瞬間のバーストダメージにだけ引き継ぎ、オーバーキルの死亡猶予へ入れるようにする。
    private bool _fromTrap;

    private Coroutine _routine;
    private GameObject _auraInstance;
    private ParticleSystemRenderer[] _auraRenderers;
    private KingSlimeBehaviour _kingSlime;
    private WaitForSeconds _tickWait;

    /// <summary>
    /// 炎上を開始する。既に燃焼中の場合は進行をリセットして掛け直す（多重スタックを避ける）。
    ///
    /// <paramref name="fromTrap"/> には、この炎上を引き起こした元の攻撃がトラップ由来かどうかを渡す
    /// （油＋炎トラップのコンボなら true）。発動瞬間のバーストダメージにのみ引き継ぐ。
    /// </summary>
    public void Begin(
        EnemyController enemy,
        int burstDamage,
        int dotPerTick,
        int tickCount,
        float tickInterval,
        GameObject burstVfxPrefab,
        GameObject auraVfxPrefab,
        float vfxScale,
        FeedbackCue igniteFeedback,
        FeedbackCue burnTickFeedback,
        bool fromTrap)
    {
        _enemy = enemy;
        _kingSlime =
            enemy.GetComponent<KingSlimeBehaviour>();
        _burstDamage = Mathf.Max(0, burstDamage);
        _dotPerTick = Mathf.Max(0, dotPerTick);
        _tickCount = Mathf.Max(0, tickCount);
        _tickInterval = Mathf.Max(0.01f, tickInterval);
        _burstVfxPrefab = burstVfxPrefab;
        _auraVfxPrefab = auraVfxPrefab;
        _vfxScale = Mathf.Max(0.01f, vfxScale);
        _igniteFeedback = igniteFeedback;
        _burnTickFeedback = burnTickFeedback;
        _fromTrap = fromTrap;
        // WaitForSeconds はコルーチンで毎回 new せず、ここで一度だけ生成して使い回す。
        _tickWait = new WaitForSeconds(_tickInterval);

        if (_routine != null)
        {
            StopCoroutine(_routine);
        }

        CleanupAura();
        _routine = StartCoroutine(RunRoutine());
    }

    private IEnumerator RunRoutine()
    {
        // 発動瞬間の大炎エフェクト（敵を覆う）。
        SpawnBurstVfx();

        // 着火音（ワンショット）。音・音量・ピッチは FeedbackCue 側で設定する。
        FeedbackPlayer.Play(_igniteFeedback, transform.position);

        // 炎上中は専用音（着火音・炎音）でダメージを表現するため、汎用の被弾音を抑制する。
        // 抑制されるのは音（被弾 FeedbackCue）のみで、被弾の白フラッシュ演出は残る。
        _enemy.SuppressNextDamageFeedback();
        // 固定バーストダメージ（弱点倍率を掛けないよう属性を渡さない）。
        // 元の攻撃がトラップ由来なら、この一撃もトラップ扱いにする。
        // 油＋炎のトラップコンボで倒したときに即死せず、オーバーキルの死亡猶予へ入るようにするため。
        // 成立済みの反応が生む二次ダメージなので、ボスのバリア（ダメージゲート）は通す。
        _enemy.TakeDamage(
            _burstDamage,
            null,
            0,
            _fromTrap,
            null,
            ignoreDamageGate: true
        );

        if (_enemy == null || _enemy.IsDead)
        {
            CleanupAura();
            Destroy(this);
            yield break;
        }

        // 継続の燃焼オーラを敵へ追従させる。
        SpawnAura();

        // 毎秒の固定 DoT を tickCount 回与える。
        for (int i = 0; i < _tickCount; i++)
        {
            yield return _tickWait;

            if (_enemy == null || _enemy.IsDead)
            {
                break;
            }

            // 汎用の被弾音を抑制し、毎秒の炎音がかき消されないようにする（被弾フラッシュは残る）。
            _enemy.SuppressNextDamageFeedback();
            // DoT は意図的にトラップ扱いにしない。トラップ扱いにすると毎tickで死亡猶予が
            // リセットされ、燃えている間ずっと敵が死ななくなるうえ、プレイヤーが何もしなくても
            // 超過ダメージが溜まってしまうため。
            _enemy.TakeDamage(
                _dotPerTick,
                ignoreDamageGate: true
            );

            // 燃焼中の毎秒の炎音（ワンショット）。DoT のパルスと同期して鳴る。
            FeedbackPlayer.Play(_burnTickFeedback, transform.position);
        }

        CleanupAura();
        _routine = null;
        Destroy(this);
    }

    private void SpawnBurstVfx()
    {
        if (_burstVfxPrefab == null)
        {
            return;
        }

        GameObject burst = Instantiate(_burstVfxPrefab, transform.position, Quaternion.identity);
        burst.transform.localScale *= _vfxScale;
        // バーストは一過性なので一定時間後に破棄する（ParticleSystem の寿命より少し長め）。
        Destroy(burst, 3f);
    }

    private void SpawnAura()
    {
        if (_auraVfxPrefab == null)
        {
            return;
        }

        // 敵に追従させるため子として生成する。
        _auraInstance = Instantiate(_auraVfxPrefab, transform.position, Quaternion.identity, transform);
        _auraInstance.transform.localPosition = Vector3.zero;
        _auraInstance.transform.localScale *= _vfxScale;
        _auraRenderers =
            _auraInstance.GetComponentsInChildren<
                ParticleSystemRenderer
            >(true);
        UpdateAuraVisibility();
    }

    private void LateUpdate()
    {
        UpdateAuraVisibility();
    }

    private void UpdateAuraVisibility()
    {
        if (_auraRenderers == null)
        {
            return;
        }

        bool shouldBeVisible =
            _kingSlime == null ||
            !_kingSlime.IsStamping;

        foreach (ParticleSystemRenderer renderer
            in _auraRenderers)
        {
            if (renderer != null &&
                renderer.enabled != shouldBeVisible)
            {
                renderer.enabled =
                    shouldBeVisible;
            }
        }
    }

    private void CleanupAura()
    {
        if (_auraInstance != null)
        {
            Destroy(_auraInstance);
            _auraInstance = null;
        }

        _auraRenderers = null;
    }

    private void OnDestroy()
    {
        CleanupAura();
    }
}
