using UnityEngine;

public class HopState : EnemyStateBase
{
    public HopState(EnemyController enemy)
     : base(enemy)
    {
    }

    public override void Enter()
    {
        // ˆÚ“®ŠJŽn
        Enemy.Behaviour.StartHop();
    }

    public override void Tick()
    {
        if (!Enemy.IsPlayerInRange())
        {
            Enemy.Behaviour.StopMoveAnimation();

            Enemy.StateMachine.ChangeState(
                Enemy.IdleState);

            return;
        }

        Enemy.Behaviour.DoHopMovement();

        Enemy.Behaviour.OnHopFinished();
    }

    public override void Exit()
    {
    }
}