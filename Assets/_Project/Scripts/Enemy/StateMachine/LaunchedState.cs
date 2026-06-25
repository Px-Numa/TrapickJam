using UnityEngine;

public class LaunchedState : EnemyStateBase
{
    private float _minAirTime;

    public LaunchedState(EnemyController enemy)
        : base(enemy)
    {
    }

    public void Setup(float minAirTime)
    {
        _minAirTime = minAirTime;
    }

    public override void Enter()
    {
    }

    public override void Tick()
    {
        _minAirTime -= Time.deltaTime;

        Enemy.DoLaunchMovement();

        if (_minAirTime > 0f)
        {
            return;
        }

        if (!Enemy.IsGrounded())
        {
            return;
        }

        if (Enemy.HasPendingStun())
        {
            float duration;

            Enemy.ConsumePendingStun(out duration);

            Enemy.ForceStun(duration);

            return;
        }

        Enemy.StateMachine.ChangeState(
            Enemy.IdleState
        );
    }

    public override void Exit()
    {
    }
}