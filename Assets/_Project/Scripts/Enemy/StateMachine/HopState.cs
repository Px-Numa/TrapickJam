using UnityEngine;

public class HopState : EnemyStateBase
{
    private float _timer;

    public HopState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {

        Enemy.Behaviour.StartHop();

        _timer = Enemy.HopMinDuration;
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        Enemy.Behaviour.DoHopMovement();


        if (_timer <= 0f && Enemy.IsGrounded())
        {
            Enemy.Behaviour.OnHopFinished();
        }
    }

    public override void Exit()
    {
    }
}