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

        // ÀÛ‚ÌˆÚ“®‘¬“x‚ğ~‚ß‚é
        Enemy.StopMovement();

        // Walkƒ‚[ƒVƒ‡ƒ“‚ğ~‚ß‚ÄIdle‚Ö–ß‚·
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