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

        _timer = Enemy.CurrentStunDuration;
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        Debug.Log(_timer);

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

            Enemy.StateMachine.ChangeState(
                Enemy.IdleState
            );
        }
    }

    public override void Exit()
    {
    }
}