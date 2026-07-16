using UnityEngine;

public class ChargerBehaviour : MonoBehaviour, IEnemyBehaviour
{
    private IEnemyContext _context;

    public void Initialize(
        IEnemyContext context)
    {
        _context = context;
    }

    public void StartHop()
    {
        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y =
            _context.DiscoveryHopForce;

        _context.VerticalVelocity =
            velocity;

        Debug.Log(
            $"HopForce={_context.DiscoveryHopForce}"
            );
    }

    public void DoHopMovement()
    {
        Transform target = _context.GetCurrentTarget();
        if (target != null)
        {
            Vector3 dir =
                target.position
                - _context.CharacterController.transform.position;

            dir.y = 0f;

            if (dir.sqrMagnitude > 0.001f)
            {
                _context.RotateVisualToward(
                    dir.normalized
                );
            }
        }

        _context.CharacterController.Move(
            _context.VerticalVelocity
            * Time.deltaTime
        );
    }

    public void DoWindupMovement()
    {
        Transform target = _context.GetCurrentTarget();
        if (target == null)
        {
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 dirToTarget =
            target.position
            - _context.CharacterController.transform.position;

        dirToTarget.y = 0f;

        if (dirToTarget.sqrMagnitude < 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        dirToTarget.Normalize();

        _context.RotateVisualToward(
            dirToTarget
        );

        Vector3 velocity =
            -dirToTarget
            * _context.WindupRetreatSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public bool StartCharge()
    {
        Transform target = _context.GetCurrentTarget();
        if (target == null)
        {
            return false;
        }

        Vector3 dir =
            target.position
            - _context.CharacterController.transform.position;

        dir.y = 0f;

        if (dir.sqrMagnitude < 0.001f)
        {
            return false;
        }

        _context.ChargeDirection =
            dir.normalized;

        _context.CurrentChargeSpeed =
            _context.ChargeSpeed;

        return true;
    }

    public void DoChargeMovement()
    {
        _context.RotateVisualToward(_context.ChargeDirection );

        Vector3 velocity =
            _context.ChargeDirection
            * _context.CurrentChargeSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );

    }

    public void DoRestMovement(float progress)
    {
        _context.CurrentChargeSpeed =
         Mathf.Lerp(
             _context.ChargeSpeed,
             0f,
             progress
         );

        Vector3 velocity =
            _context.ChargeDirection
            * _context.CurrentChargeSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void OnIdleFinished()
    {
        _context.StateMachine.ChangeState(
            _context.HopState
        );
    }

    public void OnHopFinished()
    {
        _context.StateMachine.ChangeState(
            _context.WindupState
        );
    }

    public void OnWindupFinished()
    {
        _context.StateMachine.ChangeState(
            _context.ChargeState
        );
    }

    public void OnChargeFinished()
    {
        _context.StateMachine.ChangeState(
            _context.RestState
        );
    }

    public void OnRestFinished()
    {
        _context.StateMachine.ChangeState(
            _context.IdleState
        );
    }

    public void PlayAttackAnimation()
    {
        // Chargerはまだ使わない
    }

    public void PlayHitAnimation()
    {
        // Chargerはまだ使わない
    }

    public void StopMoveAnimation()
    {
        // チャージャーでは何もしない
    }

    public bool TryStartAttack()
    {
        return false;
    }

    public void StopAttackAnimation()
    {
    }


    public bool IsAttackTargetInRange()
    {
        return false;
    }

}