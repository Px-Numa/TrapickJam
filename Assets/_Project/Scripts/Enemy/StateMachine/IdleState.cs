using UnityEngine;

public class IdleState : EnemyStateBase
{
    public IdleState(EnemyController enemy)
    : base(enemy)
    {
    }

    public override void Enter()
    {
        Debug.Log("Enter IdleState");

        Enemy.StopMovement();

        Enemy.Behaviour.StopMoveAnimation();
    }

    public override void Tick()
    {
        if (Enemy.IsTargetInRange())
        {
            Enemy.Behaviour.OnIdleFinished();
        }
    }
}