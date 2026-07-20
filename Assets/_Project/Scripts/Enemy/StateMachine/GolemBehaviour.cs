using UnityEngine;

public class GolemBehaviour :
    MonoBehaviour,
    IEnemyBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private float _moveSpeed = 2.8f;
    [SerializeField] private float _attackRange = 2.0f;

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

        if (_animator == null)
        {
            Debug.LogError(
                $"[{nameof(GolemBehaviour)}] Animatorが見つかりません。",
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
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void StopMoveAnimation()
    {
        Debug.Log("StopMoveAnimation");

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
        if (!IsAttackTargetInRange())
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

        Vector3 offset =
            target.position - _context.Position;

        offset.y = 0f;

        return offset.sqrMagnitude
            <= _attackRange * _attackRange;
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

        if (isPunch)
        {
            _attackAnimationStarted = true;

            return !_animator.IsInTransition(0)
                && stateInfo.normalizedTime >= 0.95f;
        }

        // 一度Punchに入ったあと、別ステートに移った場合
        return _attackAnimationStarted;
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
}