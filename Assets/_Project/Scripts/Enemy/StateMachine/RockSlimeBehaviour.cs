using UnityEngine;

/// <summary>
/// Heavy slime variant that advances with alternating diagonal shuffles.
/// Idle and locomotion are procedural; the shared Animator remains available
/// for attack and hit reactions.
/// </summary>
[DisallowMultipleComponent]
public sealed class RockSlimeBehaviour :
    SlimeBehaviour,
    IEnemyDamageModifier
{
    [Header("Rock Shuffle")]
    [SerializeField, Min(0f)]
    private float _shuffleMoveSpeed = 2.4f;
    [SerializeField, Min(0.05f)]
    private float _stepDuration = 0.42f;
    [SerializeField, Range(0f, 60f)]
    private float _stepAngle = 24f;
    [SerializeField, Range(0f, 20f)]
    private float _stepLeanAngle = 7f;
    [SerializeField, Min(0f)]
    private float _stepDip = 0.035f;
    [Header("Rock Attack")]
    [SerializeField, Min(0.05f)]
    private float _attackPulseDuration = 0.8f;
    [SerializeField, Min(0f)]
    private float _attackWindupDistance = 0.14f;
    [SerializeField, Range(0f, 30f)]
    private float _attackWindupLeanAngle = 7f;
    [SerializeField, Range(0f, 30f)]
    private float _attackLeanAngle = 24f;
    [SerializeField, Min(0f)]
    private float _attackLungeDistance = 0.55f;
    [SerializeField, Min(0f)]
    private float _attackDip = 0.1f;
    [SerializeField, Range(0f, 20f)]
    private float _attackImpactRollAngle = 5f;
    [Tooltip("ModelPivotなど、Animatorより外側にある見た目専用Transformを指定します。")]
    [SerializeField]
    private Transform _proceduralVisualRoot;

    private Vector3 _stepDirection;
    private Vector3 _baseLocalPosition;
    private Quaternion _baseLocalRotation;
    private float _stepTimer;
    private int _stepSide = 1;
    private bool _isProceduralMoving;
    private bool _isProceduralAttacking;
    private bool _chaseOwnsStepClock;
    private bool _hasStepDirection;
    private float _attackTimer;

    public override void Initialize(IEnemyContext context)
    {
        base.Initialize(context);

        if (_proceduralVisualRoot == null &&
            transform.childCount > 0)
        {
            _proceduralVisualRoot =
                transform.GetChild(0);
        }

        if (_proceduralVisualRoot != null)
        {
            _baseLocalPosition =
                _proceduralVisualRoot.localPosition;
            _baseLocalRotation =
                _proceduralVisualRoot.localRotation;
        }

        if (Animator != null)
        {
            Animator.enabled = false;
        }
    }

    public override void StartHop()
    {
        _chaseOwnsStepClock = true;
        BeginProceduralMovement();
        UpdateStepDirection();
    }

    public override void DoHopMovement()
    {
        Transform target = Context.GetCurrentTarget();

        if (target == null || IsAttackTargetInRange())
        {
            StopMoveAnimation();
            Context.ApplyGravityOnly();
            return;
        }

        if (AdvanceStepClock(Time.deltaTime) ||
            !_hasStepDirection)
        {
            UpdateStepDirection();
        }

        if (_stepDirection.sqrMagnitude <= 0.001f)
        {
            Context.ApplyGravityOnly();
            return;
        }

        Context.RotateVisualToward(_stepDirection);

        float phase = GetStepPhase();
        float weight = 0.35f +
            Mathf.Sin(phase * Mathf.PI) * 0.65f;
        Vector3 velocity =
            _stepDirection *
            _shuffleMoveSpeed *
            weight *
            Context.MovementSpeedMultiplier +
            Context.VerticalVelocity;

        Context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public override void StartPatrolAnimation()
    {
        _chaseOwnsStepClock = false;
        BeginProceduralMovement();
    }

    public override void StopPatrolAnimation()
    {
        StopMoveAnimation();
    }

    public override void StopMoveAnimation()
    {
        base.StopMoveAnimation();
        _isProceduralMoving = false;
        _hasStepDirection = false;
        ResetProceduralPose();
    }

    public override void PlayAttackAnimation()
    {
        _isProceduralMoving = false;
        _isProceduralAttacking = true;
        _hasStepDirection = false;
        _attackTimer = 0f;
        ResetProceduralPose();

        if (Animator != null)
        {
            if (Animator.enabled)
            {
                RestoreAnimatorBindPose();
            }

            // The regular slime clip is not scale-compatible with the stone
            // avatar, so the rock attack stays fully procedural.
            Animator.enabled = false;
        }
    }

    public override void StopAttackAnimation()
    {
        _isProceduralAttacking = false;
        _attackTimer = 0f;
        ResetProceduralPose();

        if (Animator != null)
        {
            Animator.enabled = false;
        }
    }

    public override void PlayHitAnimation()
    {
        // The rock body intentionally stays rigid outside its attack.
    }

    public int ModifyBaseDamage(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        // The shared EnemyController applies combo and weakness multipliers
        // after this base value, so combo play still matters.
        return amount > 0 ? 1 : 0;
    }

    private void LateUpdate()
    {
        if (_isProceduralAttacking)
        {
            AdvanceAttackClock(Time.deltaTime);
            ApplyProceduralAttackPose();
            return;
        }

        if (!_isProceduralMoving)
        {
            return;
        }

        if (!_chaseOwnsStepClock)
        {
            AdvanceStepClock(Time.deltaTime);
        }

        ApplyProceduralPose();
    }

    private void BeginProceduralMovement()
    {
        _isProceduralMoving = true;
        _stepTimer = 0f;
        _stepSide = -_stepSide;
        _hasStepDirection = false;
    }

    private bool AdvanceStepClock(float deltaTime)
    {
        _stepTimer += deltaTime;

        if (_stepTimer < _stepDuration)
        {
            return false;
        }

        _stepTimer %= _stepDuration;
        _stepSide = -_stepSide;
        return true;
    }

    private float GetStepPhase()
    {
        return _stepDuration > 0f
            ? Mathf.Clamp01(_stepTimer / _stepDuration)
            : 0f;
    }

    private void UpdateStepDirection()
    {
        Transform target = Context.GetCurrentTarget();

        if (target == null)
        {
            _stepDirection = Vector3.zero;
            _hasStepDirection = false;
            return;
        }

        Vector3 direction =
            target.position - Context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            _stepDirection = Vector3.zero;
            _hasStepDirection = false;
            return;
        }

        _stepDirection =
            Quaternion.AngleAxis(
                _stepAngle * _stepSide,
                Vector3.up
            ) * direction.normalized;
        _hasStepDirection = true;
    }

    private void ApplyProceduralPose()
    {
        if (_proceduralVisualRoot == null)
        {
            return;
        }

        float phase = GetStepPhase();
        float contact = Mathf.Sin(phase * Mathf.PI);
        float lean =
            _stepLeanAngle *
            contact *
            _stepSide;

        _proceduralVisualRoot.localPosition =
            _baseLocalPosition +
            Vector3.down * (_stepDip * contact);
        _proceduralVisualRoot.localRotation =
            _baseLocalRotation *
            Quaternion.Euler(0f, 0f, lean);
    }

    private void AdvanceAttackClock(float deltaTime)
    {
        _attackTimer += deltaTime;

        if (_attackTimer >= _attackPulseDuration)
        {
            _attackTimer %= _attackPulseDuration;
        }
    }

    private void ApplyProceduralAttackPose()
    {
        if (_proceduralVisualRoot == null)
        {
            return;
        }

        Transform target = Context.GetCurrentTarget();

        if (target != null)
        {
            Vector3 direction = target.position - Context.Position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                Context.RotateVisualToward(direction.normalized);
            }
        }

        float phase = _attackPulseDuration > 0f
            ? _attackTimer / _attackPulseDuration
            : 0f;

        float forwardOffset;
        float pitch;
        float dip;
        float roll = 0f;

        if (phase < 0.25f)
        {
            // Pull the whole rock backward and settle its weight before the hit.
            float progress = SmoothStep01(phase / 0.25f);
            forwardOffset = Mathf.Lerp(
                0f,
                -_attackWindupDistance,
                progress
            );
            pitch = Mathf.Lerp(
                0f,
                -_attackWindupLeanAngle,
                progress
            );
            dip = Mathf.Lerp(0f, _attackDip * 0.35f, progress);
        }
        else if (phase < 0.4f)
        {
            // Snap forward. The first contact damage occurs near this peak.
            float progress = EaseOutCubic(
                (phase - 0.25f) / 0.15f
            );
            forwardOffset = Mathf.Lerp(
                -_attackWindupDistance,
                _attackLungeDistance,
                progress
            );
            pitch = Mathf.Lerp(
                -_attackWindupLeanAngle,
                _attackLeanAngle,
                progress
            );
            dip = Mathf.Lerp(
                _attackDip * 0.35f,
                _attackDip,
                progress
            );
        }
        else if (phase < 0.55f)
        {
            // Brief impact hold and side recoil make the contact readable.
            float progress = (phase - 0.4f) / 0.15f;
            forwardOffset = Mathf.Lerp(
                _attackLungeDistance,
                _attackLungeDistance * 0.9f,
                progress
            );
            pitch = Mathf.Lerp(
                _attackLeanAngle,
                _attackLeanAngle * 0.7f,
                progress
            );
            dip = Mathf.Lerp(
                _attackDip,
                _attackDip * 0.8f,
                progress
            );
            roll = Mathf.Sin(progress * Mathf.PI) *
                _attackImpactRollAngle * _stepSide;
        }
        else
        {
            // Recover more slowly than the strike to retain a heavy feel.
            float progress = SmoothStep01(
                (phase - 0.55f) / 0.45f
            );
            forwardOffset = Mathf.Lerp(
                _attackLungeDistance * 0.9f,
                0f,
                progress
            );
            pitch = Mathf.Lerp(
                _attackLeanAngle * 0.7f,
                0f,
                progress
            );
            dip = Mathf.Lerp(
                _attackDip * 0.8f,
                0f,
                progress
            );
        }

        _proceduralVisualRoot.localPosition =
            _baseLocalPosition +
            Vector3.forward * forwardOffset +
            Vector3.down * dip;
        _proceduralVisualRoot.localRotation =
            _baseLocalRotation *
            Quaternion.Euler(pitch, 0f, roll);
    }

    private static float SmoothStep01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private static float EaseOutCubic(float value)
    {
        value = Mathf.Clamp01(value);
        float inverse = 1f - value;
        return 1f - inverse * inverse * inverse;
    }

    private void ResetProceduralPose()
    {
        if (_proceduralVisualRoot == null)
        {
            return;
        }

        _proceduralVisualRoot.localPosition =
            _baseLocalPosition;
        _proceduralVisualRoot.localRotation =
            _baseLocalRotation;
    }

    private void RestoreAnimatorBindPose()
    {
        Animator.Rebind();
        Animator.Update(0f);
    }

    private void OnDisable()
    {
        _isProceduralMoving = false;
        _isProceduralAttacking = false;
        ResetProceduralPose();

        if (Animator != null)
        {
            if (Animator.enabled)
            {
                RestoreAnimatorBindPose();
            }

            Animator.enabled = false;
        }
    }
}
