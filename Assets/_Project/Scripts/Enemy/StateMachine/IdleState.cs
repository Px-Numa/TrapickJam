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
        // コンボは即リセットせず猶予を設ける。猶予内に着地点トラップが発動すればコンボは継続する。
        // （旧実装の EnemyController.ChangeState(Idle) にあった処理。ステートマシン分離時に失われたため復元）
        Enemy.ComboTracker?.RequestReset();
    }

    public override void Tick()
    {
        if (IsActivationTargetInRange())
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
        }
    }

    /// <summary>
    /// 待機状態を終了する条件。
    /// 通常敵はプレイヤーとデコイを対象にするが、敵種固有の知覚ルールを
    /// サブクラスで差し替えられるようにする。
    /// </summary>
    protected virtual bool IsActivationTargetInRange()
    {
        return Enemy.IsTargetInRange();
    }
}
