using UnityEngine;

public class SlimeAttackState : EnemyStateBase
{
    private const float FirstHitDelay = 0.3f;
    private const float AttackInterval = 0.8f;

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
        // プレイヤーが攻撃範囲から離れたら追跡へ戻る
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
            Debug.Log("Player Damage");

            // 次の攻撃まで待つ
            _attackTimer = AttackInterval;
        }
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopAttackAnimation();
    }
}