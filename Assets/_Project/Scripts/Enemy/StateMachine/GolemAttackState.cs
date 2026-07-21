using UnityEngine;

public class GolemAttackState : EnemyStateBase
{
    private const float AttackInterval = 1.1f;

    private float _attackTimer;
    private bool _shouldLeaveAttack;

    private GolemBehaviour GolemBehaviour
    {
        get
        {
            return Enemy.Behaviour as GolemBehaviour;
        }
    }

    public GolemAttackState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();
        Enemy.Behaviour.StopMoveAnimation();

        _shouldLeaveAttack = false;

        Enemy.Behaviour.PlayAttackAnimation();
        _attackTimer = AttackInterval;
    }

    public override void Tick()
    {
        // 攻撃状態中は必ず停止
        Enemy.StopMovement();
        Enemy.ApplyGravityOnly();

        // プレイヤーが攻撃範囲外に出たことを記録
        if (!Enemy.Behaviour.IsAttackTargetInRange())
        {
            _shouldLeaveAttack = true;
        }

        // 攻撃範囲外に出てもPunch終了までは静止する
        if (_shouldLeaveAttack)
        {
            // GolemBehaviourを取得できなかった場合の保険
            if (GolemBehaviour == null)
            {
                ChangeToNextState();
                return;
            }

            if (!GolemBehaviour.IsAttackAnimationFinished())
            {
                return;
            }

            ChangeToNextState();
            return;
        }

        _attackTimer -= Time.deltaTime;

        if (_attackTimer <= 0f)
        {
            Enemy.Behaviour.PlayAttackAnimation();
            _attackTimer = AttackInterval;
        }
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopAttackAnimation();
    }

    private void ChangeToNextState()
    {
        if (Enemy.IsPlayerInRange())
        {
            Enemy.StateMachine.ChangeState(
                Enemy.HopState
            );
        }
        else
        {
            Enemy.StateMachine.ChangeState(
                Enemy.IdleState
            );
        }
    }
}