using UnityEngine;

public class StunnedState : EnemyStateBase
{
    private float _timer;

    public StunnedState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();

        // 拘束中も移動・攻撃アニメーションが再生され続けると、
        // ルート（当たり判定）は接地していても見た目だけが跳ね続けてしまう。
        // トラバサミに挟まれた敵が浮いて見える問題を防ぐため明示的に停止する。
        Enemy.Behaviour.StopMoveAnimation();
        Enemy.Behaviour.StopAttackAnimation();

        _timer = Enemy.CurrentStunDuration;
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        Enemy.DoStunnedMovement();

        if (_timer <= 0f)
        {
            if (Enemy.HasPendingStun())
            {
                float duration;

                Enemy.ConsumePendingStun(out duration);

                Enemy.ApplyStun(duration);

                return;
            }

            // 死亡猶予中の敵は待機（＝索敵の再開）ではなく DyingState へ戻る。
            Enemy.StateMachine.ChangeState(
                Enemy.NeutralState
            );
        }
    }

    public override void Exit()
    {
    }
}