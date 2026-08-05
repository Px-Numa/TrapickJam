using UnityEngine;

public class HopState : EnemyStateBase
{
    public HopState(EnemyController enemy)
       : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.Behaviour.StartHop();
    }

    public override void Tick()
    {
        // 追跡範囲外なら待機状態へ戻る
        if (!Enemy.IsChaseTargetInRange())
        {
            Enemy.Behaviour.StopMoveAnimation();

            Enemy.StateMachine.ChangeState(
                Enemy.IdleState
            );

            return;
        }

        // 攻撃可能ならAttackStateへ遷移
        if (Enemy.Behaviour.TryStartAttack())
        {
            return;
        }


        // プレイヤーを追跡しながら移動
        Enemy.Behaviour.DoHopMovement();
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopMoveAnimation();
    }
}
