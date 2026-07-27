public class IdleState : EnemyStateBase
{
    public IdleState(EnemyController enemy)
    : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();

        Enemy.Behaviour.StopMoveAnimation();
        // コンボは即リセットせず猶予を設ける。猶予内に着地点トラップが発動すればコンボは継続する。
        // （旧実装の EnemyController.ChangeState(Idle) にあった処理。ステートマシン分離時に失われたため復元）
        Enemy.ComboTracker?.RequestReset();
    }

    public override void Tick()
    {
        Enemy.ApplyGravityOnly();

        if (Enemy.IsActivationTargetInRange())
        {
            if (Enemy.Behaviour is
                IDiscoveryPauseBehaviour discoveryPause)
            {
                Enemy.DiscoveryPauseState.Setup(
                    discoveryPause.DiscoveryPauseDuration
                );
                Enemy.StateMachine.ChangeState(
                    Enemy.DiscoveryPauseState
                );
                return;
            }

            Enemy.Behaviour.OnIdleFinished();
            return;
        }

        Enemy.TryStartPatrol();
    }
}
