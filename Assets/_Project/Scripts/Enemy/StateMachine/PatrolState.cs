/// <summary>
/// 初期位置周辺を散歩する状態。
/// 敵を感知した場合は即座に待機状態へ戻し、既存の発見遷移を優先する。
/// </summary>
public sealed class PatrolState : EnemyStateBase
{
    private readonly EnemyPatrol _patrol;

    public PatrolState(
        EnemyController enemy,
        EnemyPatrol patrol)
        : base(enemy)
    {
        _patrol = patrol;
    }

    public override void Enter()
    {
        _patrol.BeginPatrol();
    }

    public override void Tick()
    {
        if (Enemy.IsActivationTargetInRange() ||
            _patrol.HasFinishedPatrol())
        {
            Enemy.StateMachine.ChangeState(
                Enemy.IdleState
            );
            return;
        }

        _patrol.DoPatrolMovement();
    }

    public override void Exit()
    {
        _patrol.EndPatrol();
    }
}
