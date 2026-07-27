using UnityEngine;

public class GolemBehaviour :
    MonoBehaviour,
    IEnemyBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private float _moveSpeed = 2.8f;
    [SerializeField] private float _attackRange = 2.0f;
    [SerializeField, Range(0f, 180f)] private float _attackAngle = 100f;
    [SerializeField] private Transform _visualRoot;

    private IEnemyContext _context;
    private Vector3 _moveDirection;
    private bool _attackAnimationStarted;

    private static readonly int IsMovingHash =
        Animator.StringToHash("IsMoving");

    private static readonly int IsAttackingHash =
        Animator.StringToHash("IsAttacking");

    public void Initialize(IEnemyContext context)
    {
        _context = context;

        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }

        if (_visualRoot == null && _animator != null)
        {
            _visualRoot = _animator.transform;
        }

        if (_animator == null)
        {
            Debug.LogError(
                $"[{nameof(GolemBehaviour)}] Animator‚ªŒ©‚Â‚©‚è‚Ü‚¹‚ñB",
                this
            );
        }
    }

    public void StartHop()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public void DoHopMovement()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            StopMoveAnimation();
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 direction =
            target.position - _context.Position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            _moveDirection = direction.normalized;

            _context.RotateVisualToward(
                _moveDirection
            );
        }

        Vector3 velocity =
            _moveDirection * _moveSpeed
            * _context.MovementSpeedMultiplier
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void StopMoveAnimation()
    {

        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, false);
        }
    }

    public void OnIdleFinished()
    {
        _context.StateMachine.ChangeState(
            _context.HopState
        );
    }

    public bool TryStartAttack()
    {
        if (!CanHitAttackTarget())
        {
            return false;
        }

        _context.StateMachine.ChangeState(
            _context.GolemAttackState
        );

        return true;
    }

    public bool IsAttackTargetInRange()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            return false;
        }

        Vector3 difference =
            target.position - _context.Position;

        difference.y = 0f;

        float targetRadius = GetTargetRadius(target);

        float effectiveRange =
            _attackRange
            + _context.CharacterController.radius
            + targetRadius;

        return difference.sqrMagnitude
            <= effectiveRange * effectiveRange;
    }

    public bool IsAttackAnimationFinished()
    {
        if (_animator == null)
        {
            return true;
        }

        AnimatorStateInfo stateInfo =
            _animator.GetCurrentAnimatorStateInfo(0);

        bool isPunch =
            stateInfo.IsName("Golem_Punch");

        if (!_attackAnimationStarted)
        {
            if (isPunch)
            {
                _attackAnimationStarted = true;
            }

            return false;
        }

        if (isPunch)
        {
            return !_animator.IsInTransition(0)
                && stateInfo.normalizedTime >= 0.95f;
        }

        return true;
    }

    public void OnHopFinished()
    {
    }

    public void PlayAttackAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _attackAnimationStarted = false;

        _animator.SetBool(IsMovingHash, false);
        _animator.ResetTrigger(IsAttackingHash);
        _animator.SetTrigger(IsAttackingHash);
    }

    public void StopAttackAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.ResetTrigger(IsAttackingHash);
    }

    public void PlayHitAnimation()
    {
    }

    public void DoWindupMovement()
    {
        _context.ApplyGravityOnly();
    }

    public bool StartCharge()
    {
        return false;
    }

    public void DoChargeMovement()
    {
        _context.ApplyGravityOnly();
    }

    public void DoRestMovement(float progress)
    {
        _context.ApplyGravityOnly();
    }

    public void OnWindupFinished()
    {
    }

    public void OnChargeFinished()
    {
    }

    public void OnRestFinished()
    {
        _context.StateMachine.ChangeState(
            _context.IdleState
        );
    }

    public void FaceAttackTarget()
    {
        if (_context == null)
        {
            return;
        }

        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            return;
        }

        Vector3 direction =
            target.position - _context.Position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        direction.Normalize();

        _context.RotateVisualToward(direction);

    }

    private float GetTargetRadius(Transform target)
    {
        CharacterController targetController =
            target.GetComponent<CharacterController>();

        if (targetController == null)
        {
            targetController =
                target.GetComponentInParent<CharacterController>();
        }

        return targetController != null
            ? targetController.radius
            : 0f;
    }

    public bool CanHitAttackTarget()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            return false;
        }

        Vector3 directionToTarget =
            target.position - _context.Position;

        directionToTarget.y = 0f;

        if (directionToTarget.sqrMagnitude < 0.001f)
        {
            return true;
        }

        float targetRadius = GetTargetRadius(target);

        float effectiveRange =
            _attackRange
            + _context.CharacterController.radius
            + targetRadius;

        if (directionToTarget.sqrMagnitude
            > effectiveRange * effectiveRange)
        {
            return false;
        }

        Vector3 forward =
            _visualRoot != null
            ? -_visualRoot.forward
            : transform.forward;

        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
        {
            return false;
        }

        float angle = Vector3.Angle(
            forward.normalized,
            directionToTarget.normalized
        );

        return angle <= _attackAngle * 0.5f;
    }

    public bool IsPlayingAttackAnimation()
    {
        if (_animator == null)
        {
            return false;
        }

        AnimatorStateInfo stateInfo =
            _animator.GetCurrentAnimatorStateInfo(0);

        return stateInfo.IsName("Golem_Punch");
    }
}