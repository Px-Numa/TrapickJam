using UnityEngine;

public class IdleState : EnemyStateBase
{
    public IdleState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();
    }

    public override void Tick()
    {
        if (Enemy.IsPlayerInRange())
        {
            Enemy.Behaviour.OnIdleFinished();
        }
    }
}