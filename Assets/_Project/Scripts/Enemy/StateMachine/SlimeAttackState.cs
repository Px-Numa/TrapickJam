using UnityEngine;

/// <summary>
/// スライムの攻撃状態。
/// 攻撃範囲内のターゲット（プレイヤーまたはデコイ）に対して、一定間隔で
/// 接触ダメージ（IChargeDamageable.OnChargeHit）を与え続ける。
/// ターゲットが攻撃範囲から離れたら追跡（HopState）へ戻る。
///
/// ダメージ量は受け手側で決まる（PlayerHealth の突進接触ダメージ設定、
/// DecoyController の被弾ペナルティ設定）ため、この状態は量を持たない。
/// プレイヤー側の無敵時間・被弾演出も受け手側の既存処理がそのまま機能する。
/// </summary>
public class SlimeAttackState : EnemyStateBase
{
    // 攻撃状態に入ってから最初のダメージ発生までの待ち時間（秒）。
    private const float FirstHitDelay = 0.3f;
    // 2回目以降のダメージ発生間隔（秒）。
    private const float AttackInterval = 0.8f;

    // 次のダメージ発生までの残り時間（秒）。Tick で減算する。
    private float _attackTimer;

    public SlimeAttackState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.Behaviour.PlayAttackAnimation();

        // 攻撃開始後、最初のダメージまで少し待つ
        _attackTimer = FirstHitDelay;
    }

    public override void Tick()
    {
        // ターゲットが攻撃範囲から離れたら追跡へ戻る
        if (!Enemy.Behaviour.IsAttackTargetInRange())
        {
            Enemy.StateMachine.ChangeState(
                Enemy.HopState
            );

            return;
        }

        _attackTimer -= Time.deltaTime;

        if (_attackTimer <= 0f)
        {
            // 範囲内のターゲットへ接触ダメージを与える
            DamageTarget();

            // 次の攻撃まで待つ
            _attackTimer = AttackInterval;
        }
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopAttackAnimation();
    }

    /// <summary>
    /// 現在のターゲット（プレイヤーまたはデコイ）へ接触ダメージを与える。
    /// 突進被弾と同じ IChargeDamageable 経路を使うことで、
    /// プレイヤーの無敵時間・被弾演出、デコイの寿命減少がそのまま適用される。
    /// </summary>
    private void DamageTarget()
    {
        Transform target = Enemy.GetCurrentTarget();

        // 範囲判定直後でも、同フレームでターゲットが破棄される可能性があるため null ガードする
        if (target == null)
        {
            return;
        }

        // ターゲットのコライダーが子にある構成でも拾えるよう、親方向へ探索する
        IChargeDamageable damageable =
            target.GetComponentInParent<IChargeDamageable>();

        if (damageable == null)
        {
            return;
        }

        damageable.OnChargeHit();

        if (Enemy.Behaviour is SlimeBehaviour slimeBehaviour)
        {
            slimeBehaviour.PlayAttackFeedback(target.position);
        }
    }
}
