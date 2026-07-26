using UnityEngine;

/// <summary>
/// キングスライムの通常攻撃を一回だけ実行し、次の攻撃選択へ戻す。
/// </summary>
public sealed class KingSlimeNormalAttackState :
    EnemyStateBase
{
    private readonly KingSlimeBehaviour _behaviour;
    private float _elapsedTime;
    private bool _hasDamaged;

    public KingSlimeNormalAttackState(
        EnemyController enemy,
        KingSlimeBehaviour behaviour)
        : base(enemy)
    {
        _behaviour = behaviour;
    }

    public override void Enter()
    {
        Enemy.StopMovement();
        _elapsedTime = 0f;
        _hasDamaged = false;
        _behaviour.FaceCurrentTarget();
        _behaviour.BeginNormalAttack();
    }

    public override void Tick()
    {
        Enemy.StopMovement();
        Enemy.ApplyGravityOnly();
        _behaviour.FaceCurrentTarget();

        _elapsedTime += Time.deltaTime;

        if (!_hasDamaged &&
            _elapsedTime >=
                _behaviour.NormalHitDelay)
        {
            _hasDamaged = true;
            _behaviour.DamageCurrentTarget();
        }

        if (_elapsedTime <
            _behaviour.NormalAttackDuration)
        {
            return;
        }

        ChangeToNextState();
    }

    public override void Exit()
    {
        _behaviour.EndNormalAttack();
    }

    private void ChangeToNextState()
    {
        Enemy.StateMachine.ChangeState(
            Enemy.IsActivationTargetInRange()
                ? Enemy.HopState
                : Enemy.IdleState
        );
    }
}
