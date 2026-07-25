using UnityEngine;

public class GolemAttackState : EnemyStateBase
{
    private const float FirstHitDelay = 1.2f;

    private const float AttackInterval = 0.3f;

    private float _attackTimer;

    private bool _hasDamagedThisAttack;
    private bool _isWaitingForNextAttack;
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

        StartAttack();
    }

    public override void Tick()
    {
        Enemy.StopMovement();
        Enemy.ApplyGravityOnly();

        if (GolemBehaviour != null
            && !GolemBehaviour.CanHitAttackTarget())
        {
            _shouldLeaveAttack = true;
        }

        if (_isWaitingForNextAttack)
        {
            UpdateNextAttackWait();
            return;
        }

        UpdateCurrentAttack();
    }

    public override void Exit()
    {
        Enemy.Behaviour.StopAttackAnimation();
    }

    private void StartAttack()
    {
        GolemBehaviour?.FaceAttackTarget();

        _hasDamagedThisAttack = false;
        _isWaitingForNextAttack = false;
        _shouldLeaveAttack = false;

        _attackTimer = FirstHitDelay;

        Enemy.Behaviour.PlayAttackAnimation();
    }

    private void UpdateCurrentAttack()
    {
        if (!_hasDamagedThisAttack)
        {
            _attackTimer -= Time.deltaTime;

            if (_attackTimer <= 0f)
            {
                _hasDamagedThisAttack = true;

                if (!_shouldLeaveAttack)
                {
                    DamageTarget();
                }
            }
        }

        if (GolemBehaviour != null
            && !GolemBehaviour.IsAttackAnimationFinished())
        {
            return;
        }

        if (_shouldLeaveAttack)
        {
            ChangeToNextState();
            return;
        }

        _isWaitingForNextAttack = true;
        _attackTimer = AttackInterval;
    }

    private void UpdateNextAttackWait()
    {
        if (_shouldLeaveAttack)
        {
            ChangeToNextState();
            return;
        }

        _attackTimer -= Time.deltaTime;

        if (_attackTimer > 0f)
        {
            return;
        }

        StartAttack();
    }

    private void DamageTarget()
    {
        Transform target = Enemy.GetCurrentTarget();

        if (target == null)
        {
            return;
        }

        if (GolemBehaviour != null
            && !GolemBehaviour.CanHitAttackTarget())
        {
            return;
        }

        IChargeDamageable damageable =
            target.GetComponentInParent<IChargeDamageable>();

        if (damageable == null)
        {
            damageable =
                target.GetComponentInChildren<IChargeDamageable>();
        }

        if (damageable == null)
        {
            return;
        }

        damageable.OnChargeHit();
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