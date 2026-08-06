/// <summary>
/// プレイヤーから逃げるメタルスライム専用状態。
/// 攻撃系の状態を経由せず、所定の道のりを進むまで逃走を継続する。
/// </summary>
public sealed class MetalSlimeFleeState : EnemyStateBase
{
    private readonly MetalSlimeBehaviour _behaviour;

    public MetalSlimeFleeState(
        EnemyController enemy,
        MetalSlimeBehaviour behaviour)
        : base(enemy)
    {
        _behaviour = behaviour;
    }

    public override void Enter()
    {
        _behaviour.StartHop();
    }

    public override void Tick()
    {
        if (_behaviour.HasFinishedFleeRoute())
        {
            if (_behaviour.CanBeDiscovered())
            {
                _behaviour.StartHop();
                return;
            }

            Enemy.StateMachine.ChangeState(Enemy.IdleState);
            return;
        }

        _behaviour.DoHopMovement();
    }

    public override void Exit()
    {
        _behaviour.StopMoveAnimation();
    }
}
