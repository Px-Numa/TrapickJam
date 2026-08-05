using UnityEngine;

public class SlimeBehaviour :
    MonoBehaviour,
    IEnemyBehaviour,
    IDiscoveryPauseBehaviour,
    IPatrolAnimationBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private float _moveSpeed = 2.0f;
    [SerializeField] private FeedbackCue _attackFeedback;
    [Tooltip("通常攻撃が届く、敵とターゲットの足元の最大高低差です。")]
    [SerializeField, Min(0f)]
    private float _maximumAttackHeightDifference =
        1.5f;
    [Tooltip("ビックリマーク表示後、追跡を開始するまで停止する秒数です。")]
    [SerializeField, Min(0f)]
    private float _discoveryPauseDuration = 0.35f;

    // 突進開始時に与える上方向の初速。跳び上がりながら突進する挙動の高さを決める。
    [SerializeField] private float _chargeHopForce = 8.0f;

    // 突進開始時の水平速度。EnemyController の _chargeSpeed とは別に、
    // スライムの突進は立ち上がりを緩やかにするため独立した値を持つ。
    [SerializeField] private float _chargeStartSpeed = 4.0f;

    private Vector3 _moveDirection;
    private IEnemyContext _context;

    protected Animator Animator => _animator;
    protected IEnemyContext Context => _context;

    private static readonly int IsMovingHash =
        Animator.StringToHash("IsMoving");

    private static readonly int IsAttackingHash =
        Animator.StringToHash("IsAttacking");

    private static readonly int HitHash =
        Animator.StringToHash("Hit");

    public float DiscoveryPauseDuration =>
        _discoveryPauseDuration;

    public void DoDiscoveryPause()
    {
        Transform target = _context.GetCurrentTarget();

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

    public virtual void Initialize(IEnemyContext context)
    {
        _context = context;

        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }

        if (_animator == null)
        {
            Debug.LogError(
                $"[{nameof(SlimeBehaviour)}] " +
                $"{name} の子オブジェクトにAnimatorがありません。"
            );
        }
    }

    public virtual void PlayAttackAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.SetBool(IsMovingHash, false);
        _animator.SetBool(IsAttackingHash, true);
    }

    public virtual void PlayHitAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.SetTrigger(HitHash);
    }

    protected void ClearHitAnimationTrigger()
    {
        if (_animator != null)
        {
            _animator.ResetTrigger(HitHash);
        }
    }

    public void PlayAttackFeedback(Vector3 position)
    {
        FeedbackPlayer.Play(_attackFeedback, position, transform.forward);
    }

    public virtual void StopMoveAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.SetBool(IsMovingHash, false);
    }

    public virtual void StartPatrolAnimation()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public virtual void StopPatrolAnimation()
    {
        StopMoveAnimation();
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

        if (
            Mathf.Abs(difference.y) >
            _maximumAttackHeightDifference
        )
        {
            return false;
        }

        difference.y = 0f;

        float targetRadius = 0f;

        CharacterController targetController =
            target.GetComponent<CharacterController>();

        if (targetController != null)
        {
            targetRadius = targetController.radius;
        }

        float attackDistance =
            _context.AttackRange
            + _context.CharacterController.radius
            + targetRadius;

        return difference.sqrMagnitude
            <= attackDistance * attackDistance;
    }

    public virtual void StartHop()
    {
        Transform target = _context.GetCurrentTarget();

        if (target != null)
        {
            UpdateMoveDirection(target);
        }

        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public virtual void DoHopMovement()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            StopMoveAnimation();
            _context.ApplyGravityOnly();
            return;
        }

        if (IsAttackTargetInRange())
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

    private void UpdateMoveDirection(Transform target)
    {
        Vector3 direction =
            target.position - _context.Position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            _moveDirection = direction.normalized;
        }
    }

    public virtual void DoWindupMovement()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 directionToTarget =
            target.position
            - _context.CharacterController.transform.position;

        directionToTarget.y = 0f;

        if (directionToTarget.sqrMagnitude < 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        directionToTarget.Normalize();

        _context.RotateVisualToward(directionToTarget);

        Vector3 velocity =
            -directionToTarget
            * _context.WindupRetreatSpeed
            * _context.MovementSpeedMultiplier
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public virtual bool StartCharge()
    {
        Transform target = _context.GetCurrentTarget();

        if (target == null)
        {
            return false;
        }

        Vector3 direction =
            target.position
            - _context.CharacterController.transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return false;
        }

        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y = _chargeHopForce;

        _context.VerticalVelocity = velocity;
        _context.ChargeDirection = direction.normalized;
        _context.CurrentChargeSpeed = _chargeStartSpeed;

        return true;
    }

    public virtual void DoChargeMovement()
    {
        _context.RotateVisualToward(
            _context.ChargeDirection
        );

        Vector3 velocity =
            _context.ChargeDirection
            * _context.CurrentChargeSpeed
            * _context.MovementSpeedMultiplier
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public virtual void DoRestMovement(float progress)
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
            * _context.MovementSpeedMultiplier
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
            _context.IdleState
        );
    }

    public virtual bool TryStartAttack()
    {
        if (!IsAttackTargetInRange())
        {
            return false;
        }

        StopMoveAnimation();

        _context.StateMachine.ChangeState(
            _context.SlimeAttackState
        );

        return true;
    }

    public virtual void StopAttackAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.SetBool(IsAttackingHash, false);
    }
}
