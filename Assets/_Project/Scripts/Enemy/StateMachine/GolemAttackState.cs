using UnityEngine;

public class GolemAttackState : EnemyStateBase
{
    private const float AttackInterval = 1.1f;

    private float _attackTimer;
    private bool _shouldLeaveAttack;

    private GolemBehaviour GolemBehaviour =>
        Enemy.Behaviour as GolemBehaviour;

    public GolemAttackState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();
        Enemy.Behaviour.StopMoveAnimation();

        _shouldLeaveAttack = false;

        GolemBehaviour?.FaceAttackTarget();

        Enemy.Behaviour.PlayAttackAnimation();

        _attackTimer = AttackInterval;
    }

    public override void Tick()
    {
        Enemy.StopMovement();
        Enemy.ApplyGravityOnly();

        if (GolemBehaviour != null
            && !GolemBehaviour.IsPlayingAttackAnimation())
        {
            GolemBehaviour.FaceAttackTarget();
        }

        if (!Enemy.Behaviour.IsAttackTargetInRange())
        {
            _shouldLeaveAttack = true;
        }

        if (_shouldLeaveAttack)
        {
            if (GolemBehaviour != null
                && !GolemBehaviour.IsAttackAnimationFinished())
            {
                return;
            }

            ChangeToNextState();
            return;
        }

        _attackTimer -= Time.deltaTime;

        if (_attackTimer <= 0f)
        {

            GolemBehaviour?.FaceAttackTarget();

            Enemy.Behaviour.PlayAttackAnimation();

            _attackTimer = AttackInterval;
        }
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopAttackAnimation();
    }

    private void ChangeToNextState()
    {
        if (Enemy.IsPlayerInRange())
        {
            Enemy.StateMachine.ChangeState(
                Enemy.HopState
            );
        }
        else
        {
            Enemy.StateMachine.ChangeState(
                Enemy.IdleState
            );
        }
    }
}