using UnityEngine;

public class SlimeBehaviour :
    MonoBehaviour,
    IEnemyBehaviour
{
    private Vector3 _hopDirection;

    private IEnemyContext _context;

    private bool IsInAttackRange()
    {
        if (_context.PlayerTransform == null)
            return false;

        float distance =
            Vector3.Distance(
                _context.Position,
                _context.PlayerTransform.position
            );

        return distance <= _context.AttackRange;
    }

    public void Initialize(
        IEnemyContext context)
    {
        _context = context;
    }

    public void StartHop()
    {
        Vector3 dir =
      _context.PlayerTransform.position
      - _context.Position;

        dir.y = 0f;

        if (dir.sqrMagnitude > 0.001f)
        {
            _hopDirection = dir.normalized;
        }

        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y = 4f;

        _context.VerticalVelocity =
            velocity;
    }

    public void DoHopMovement()
    {
        Vector3 velocity =
      _hopDirection * 2f
      + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void DoWindupMovement()
    {
        if (_context.PlayerTransform == null)
        {
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 dirToPlayer =
            _context.PlayerTransform.position
            - _context.CharacterController.transform.position;

        dirToPlayer.y = 0f;

        if (dirToPlayer.sqrMagnitude < 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        dirToPlayer.Normalize();

        _context.RotateVisualToward(
            dirToPlayer
        );

        Vector3 velocity =
            -dirToPlayer
            * _context.WindupRetreatSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public bool StartCharge()
    {
        if (_context.PlayerTransform == null)
        {
            return false;
        }

        Vector3 dir =
            _context.PlayerTransform.position
            - _context.CharacterController.transform.position;

        dir.y = 0f;

        if (dir.sqrMagnitude < 0.001f)
        {
            return false;
        }

        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y = 8f;

        _context.VerticalVelocity =
            velocity;

        _context.ChargeDirection =
            dir.normalized;

        _context.CurrentChargeSpeed =
            4f;

        return true;
    }

    public void DoChargeMovement()
    {
        _context.RotateVisualToward(_context.ChargeDirection);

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
        _context.ChargeState
        );
        return;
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
}