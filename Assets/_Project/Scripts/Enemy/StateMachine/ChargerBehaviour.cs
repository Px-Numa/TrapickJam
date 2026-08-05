using UnityEngine;

public sealed class ChargerBehaviour :
    MonoBehaviour,
    IEnemyBehaviour,
    IDiscoveryPauseBehaviour,
    IPatrolAnimationBehaviour,
    IChargeStatePresentation
{
    [Header("Animation")]
    [SerializeField]
    private Animator _animator;
    [SerializeField, Min(0f)]
    private float _discoveryPauseDuration = 0.35f;

    [Header("Charge VFX")]
    [SerializeField]
    private FireChargeVFX _chargeVfx;

    private static readonly int IsMovingHash =
        Animator.StringToHash("IsMoving");
    private static readonly int HitHash =
        Animator.StringToHash("Hit");

    private IEnemyContext _context;
    private float _hopElapsed;

    public float DiscoveryPauseDuration =>
        _discoveryPauseDuration;

    public void Initialize(
        IEnemyContext context)
    {
        _context = context;

        if (_animator == null)
        {
            _animator =
                GetComponentInChildren<Animator>();
        }

        if (_chargeVfx == null)
        {
            _chargeVfx =
                GetComponent<FireChargeVFX>();
        }

        if (_animator == null)
        {
            Debug.LogError(
                $"[{nameof(ChargerBehaviour)}] " +
                $"{name} requires an Animator.",
                this
            );
        }
    }

    public void DoDiscoveryPause()
    {
        FaceCurrentTarget();
    }

    public void StartHop()
    {
        Vector3 velocity =
            _context.VerticalVelocity;
        velocity.y = _context.DiscoveryHopForce;
        _context.VerticalVelocity = velocity;
        _hopElapsed = 0f;
        SetMoving(true);
    }

    public void DoHopMovement()
    {
        _hopElapsed += Time.deltaTime;
        FaceCurrentTarget();

        _context.CharacterController.Move(
            _context.VerticalVelocity *
            Time.deltaTime
        );

        if (_hopElapsed >=
                _context.HopMinDuration &&
            _context.CharacterController.isGrounded &&
            _context.VerticalVelocity.y <= 0f)
        {
            OnHopFinished();
        }
    }

    public void DoWindupMovement()
    {
        Transform target =
            _context.GetCurrentTarget();

        if (target == null)
        {
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 direction =
            target.position -
            _context.CharacterController
                .transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        direction.Normalize();
        _context.RotateVisualToward(direction);

        Vector3 velocity =
            -direction *
            _context.WindupRetreatSpeed *
            _context.MovementSpeedMultiplier +
            _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public bool StartCharge()
    {
        Transform target =
            _context.GetCurrentTarget();

        if (target == null)
        {
            return false;
        }

        Vector3 direction =
            target.position -
            _context.CharacterController
                .transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return false;
        }

        _context.ChargeDirection =
            direction.normalized;
        _context.CurrentChargeSpeed =
            _context.ChargeSpeed;
        SetMoving(true);
        return true;
    }

    public void DoChargeMovement()
    {
        _context.RotateVisualToward(
            _context.ChargeDirection
        );

        Vector3 velocity =
            _context.ChargeDirection *
            _context.CurrentChargeSpeed *
            _context.MovementSpeedMultiplier +
            _context.VerticalVelocity;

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
            _context.ChargeDirection *
            _context.CurrentChargeSpeed *
            _context.MovementSpeedMultiplier +
            _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void BeginChargePresentation()
    {
        SetMoving(true);
        _chargeVfx?.BeginCharge();
    }

    public void EndChargePresentation()
    {
        _chargeVfx?.EndCharge();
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
        StopMoveAnimation();
        _context.StateMachine.ChangeState(
            _context.IsChaseTargetInRange()
                ? _context.HopState
                : _context.IdleState
        );
    }

    public void PlayHitAnimation()
    {
        if (_animator != null)
        {
            _animator.SetTrigger(HitHash);
        }
    }

    public void StopMoveAnimation()
    {
        SetMoving(false);
    }

    public void StartPatrolAnimation()
    {
        SetMoving(true);
    }

    public void StopPatrolAnimation()
    {
        StopMoveAnimation();
    }

    public void PlayAttackAnimation()
    {
    }

    public void StopAttackAnimation()
    {
    }

    public bool TryStartAttack()
    {
        return false;
    }

    public bool IsAttackTargetInRange()
    {
        return false;
    }

    private void FaceCurrentTarget()
    {
        Transform target =
            _context.GetCurrentTarget();

        if (target == null)
        {
            return;
        }

        Vector3 direction =
            target.position - _context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            _context.RotateVisualToward(
                direction.normalized
            );
        }
    }

    private void SetMoving(bool isMoving)
    {
        if (_animator != null)
        {
            _animator.SetBool(
                IsMovingHash,
                isMoving
            );
        }
    }

    private void OnDisable()
    {
        _chargeVfx?.StopImmediate();
    }
}
