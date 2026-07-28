using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 通常スライムの移動・知覚を引き継ぎ、キング専用の通常攻撃とStampを選択する。
/// </summary>
public sealed class KingSlimeBehaviour :
    SlimeBehaviour
{
    [Header("Normal Attack")]
    [SerializeField, Min(0f)]
    private float _normalHitDelay = 0.35f;
    [SerializeField, Min(0.1f)]
    private float _normalAttackDuration = 1.1f;

    [Header("Stamp Selection")]
    [SerializeField, Min(0.1f)]
    private float _stampTriggerRange = 8f;
    [SerializeField, Min(0f)]
    private float _stampCooldown = 6f;

    [Header("Stamp Movement")]
    [SerializeField, Min(0f)]
    private float _stampWindupDuration = 0.35f;
    [SerializeField, Min(0.1f)]
    private float _stampLaunchSpeed = 11f;
    [SerializeField, Min(0f)]
    private float _stampMaximumTravelDistance = 6f;
    [Tooltip("デコイへのStamp時に、互いのコライダー間へ確保する水平距離です。")]
    [SerializeField, Min(0f)]
    private float _stampDecoyClearance = 0.25f;
    [SerializeField, Min(0f)]
    private float _stampMinimumAirTime = 0.25f;
    [SerializeField, Min(0.1f)]
    private float _stampMaximumAirTime = 2.5f;
    [SerializeField, Range(0f, 1f)]
    private float _stampImpactNormalizedTime = 0.76f;
    [SerializeField, Min(0f)]
    private float _stampImpactSyncTimeout = 0.5f;
    [SerializeField, Min(0f)]
    private float _stampRecoveryDuration = 0.45f;

    [Header("Stamp Landing Preview")]
    [SerializeField, Min(0.1f)]
    private float _landingIndicatorCenterRadius = 0.8f;
    [SerializeField, Min(0.02f)]
    private float _landingIndicatorLineWidth = 0.18f;
    [SerializeField, Min(0.1f)]
    private float _landingIndicatorPulsePeriod = 0.65f;
    [SerializeField, Min(0f)]
    private float _landingIndicatorSurfaceOffset = 0.08f;
    [SerializeField, Min(0f)]
    private float _landingIndicatorRaycastHeight = 8f;
    [SerializeField, Min(0.1f)]
    private float _landingIndicatorRaycastDistance = 24f;
    [SerializeField]
    private LayerMask _landingIndicatorGroundLayers =
        1 << 3;
    [SerializeField]
    private Color _landingIndicatorColor =
        new Color(1f, 0.15f, 0.05f, 0.9f);

    [Header("Stamp Shockwave")]
    [SerializeField, Min(0.1f)]
    private float _shockwaveRadius = 6.5f;
    [SerializeField, Min(0f)]
    private float _shockwaveHeightTolerance = 2f;
    [SerializeField, Min(0f)]
    private float _shockwaveKnockbackDistance = 4f;
    [SerializeField, Min(0.01f)]
    private float _shockwaveKnockbackDuration = 0.45f;
    [SerializeField]
    private LayerMask _shockwaveTargetLayers = ~0;
    [SerializeField, Min(0.05f)]
    private float _shockwaveVisualDuration = 0.45f;
    [SerializeField]
    private Color _shockwaveColor =
        new Color(1f, 0.75f, 0.2f, 0.9f);

    private const int MaximumShockwaveColliders = 32;
    private const int MaximumShockwaveTargets = 16;

    private static readonly int StampHash =
        UnityEngine.Animator.StringToHash("Stamp");
    private static readonly int NormalAttackHash =
        UnityEngine.Animator.StringToHash(
            "NormalAttack"
        );
    private static readonly int StampStateHash =
        UnityEngine.Animator.StringToHash(
            "body|body|slime_Stamp"
        );
    private static readonly int StampStateFullPathHash =
        UnityEngine.Animator.StringToHash(
            "Base Layer.body|body|slime_Stamp"
        );

    private readonly Collider[] _shockwaveColliders =
        new Collider[MaximumShockwaveColliders];
    private readonly IChargeDamageable[] _shockwaveTargets =
        new IChargeDamageable[MaximumShockwaveTargets];
    private readonly List<Collider>
        _ignoredStampTargetColliders =
            new List<Collider>(4);

    private EnemyController _enemy;
    private KingSlimeNormalAttackState _normalAttackState;
    private KingSlimeStampState _stampState;
    private Vector3 _stampDirection;
    private float _stampHorizontalSpeed;
    private float _nextStampTime;
    private bool _hasStampAnimationReachedImpact;
    private Vector3 _stampDestination;
    private KingSlimeLandingIndicator
        _landingIndicator;
    private Collider _stampCollisionSource;

    public float NormalHitDelay => _normalHitDelay;
    public float NormalAttackDuration =>
        _normalAttackDuration;
    public float StampWindupDuration =>
        _stampWindupDuration;
    public float StampMinimumAirTime =>
        _stampMinimumAirTime;
    public float StampMaximumAirTime =>
        _stampMaximumAirTime;
    public float StampImpactSyncTimeout =>
        _stampImpactSyncTimeout;
    public float StampRecoveryDuration =>
        _stampRecoveryDuration;
    public bool IsStamping =>
        _enemy != null &&
        _enemy.StateMachine.CurrentState ==
            _stampState;

    public override void Initialize(
        IEnemyContext context)
    {
        base.Initialize(context);

        _enemy = context as EnemyController;

        if (_enemy == null)
        {
            Debug.LogError(
                $"[{nameof(KingSlimeBehaviour)}] " +
                "EnemyController context is required.",
                this
            );
            return;
        }

        _normalAttackState =
            new KingSlimeNormalAttackState(
                _enemy,
                this
            );
        _stampState =
            new KingSlimeStampState(
                _enemy,
                this
            );

        CreateLandingIndicator();
    }

    public override bool TryStartAttack()
    {
        if (_enemy == null)
        {
            return false;
        }

        if (CanStartStamp())
        {
            _nextStampTime =
                Time.time + _stampCooldown;
            StopMoveAnimation();
            _enemy.StateMachine.ChangeState(
                _stampState
            );
            return true;
        }

        if (!IsAttackTargetInRange())
        {
            return false;
        }

        StopMoveAnimation();
        _enemy.StateMachine.ChangeState(
            _normalAttackState
        );
        return true;
    }

    public override void PlayHitAnimation()
    {
        if (_enemy != null &&
            _enemy.StateMachine.CurrentState == _stampState)
        {
            return;
        }

        base.PlayHitAnimation();
    }

    public void FaceCurrentTarget()
    {
        Transform target = Context.GetCurrentTarget();

        if (target == null)
        {
            return;
        }

        Vector3 direction =
            target.position - Context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            Context.RotateVisualToward(
                direction.normalized
            );
        }
    }

    public void DamageCurrentTarget()
    {
        if (!IsAttackTargetInRange())
        {
            return;
        }

        Transform target = Context.GetCurrentTarget();

        if (target == null)
        {
            return;
        }

        IChargeDamageable damageable =
            target.GetComponentInParent<
                IChargeDamageable
            >();

        if (damageable == null)
        {
            damageable =
                target.GetComponentInChildren<
                    IChargeDamageable
                >();
        }

        if (damageable == null)
        {
            return;
        }

        damageable.OnChargeHit();
        PlayAttackFeedback(target.position);
    }

    public void BeginNormalAttack()
    {
        StopMoveAnimation();
        PlayAttackAnimation();

        if (Animator != null)
        {
            Animator.ResetTrigger(NormalAttackHash);
            Animator.SetTrigger(NormalAttackHash);
        }
    }

    public void EndNormalAttack()
    {
        StopAttackAnimation();

        if (Animator != null)
        {
            Animator.ResetTrigger(NormalAttackHash);
        }
    }

    public void BeginStamp()
    {
        StopMoveAnimation();
        StopAttackAnimation();
        ClearHitAnimationTrigger();
        Transform target = Context.GetCurrentTarget();
        LockStampDestination(target);
        IgnoreStampTargetCollisions(target);
        FaceStampDestination();
        _hasStampAnimationReachedImpact = false;

        if (Animator != null)
        {
            Animator.ResetTrigger(StampHash);
            Animator.Play(
                StampStateFullPathHash,
                0,
                0f
            );
        }
    }

    public void LaunchStamp()
    {
        Vector3 displacement =
            _stampDestination - Context.Position;

        displacement.y = 0f;
        displacement =
            Vector3.ClampMagnitude(
                displacement,
                _stampMaximumTravelDistance
            );

        _stampDirection =
            displacement.sqrMagnitude > 0.001f
                ? displacement.normalized
                : Vector3.zero;

        float estimatedAirTime =
            Mathf.Max(
                0.1f,
                2f * _stampLaunchSpeed /
                Mathf.Abs(EnemyController.Gravity)
            );

        _stampHorizontalSpeed =
            displacement.magnitude /
            estimatedAirTime;

        Vector3 velocity =
            Context.VerticalVelocity;
        velocity.y = _stampLaunchSpeed;
        Context.VerticalVelocity = velocity;
    }

    public void DoStampMovement()
    {
        if (_stampDirection.sqrMagnitude > 0.001f)
        {
            Context.RotateVisualToward(
                _stampDirection
            );
        }

        Vector3 velocity =
            _stampDirection *
            _stampHorizontalSpeed +
            Context.VerticalVelocity;

        Context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void ApplyStampImpact()
    {
        _stampHorizontalSpeed = 0f;
        HideLandingIndicator();

        Vector3 impactPosition =
            Context.Position;

        KingSlimeShockwaveEffect.Create(
            impactPosition,
            _shockwaveRadius,
            _shockwaveVisualDuration,
            _shockwaveColor
        );

        int hitCount =
            Physics.OverlapSphereNonAlloc(
                impactPosition,
                _shockwaveRadius,
                _shockwaveColliders,
                _shockwaveTargetLayers,
                QueryTriggerInteraction.Collide
            );
        int targetCount = 0;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _shockwaveColliders[i];
            _shockwaveColliders[i] = null;

            if (hit == null)
            {
                continue;
            }

            IChargeDamageable damageable =
                hit.GetComponentInParent<
                    IChargeDamageable
                >();

            if (damageable == null ||
                ContainsTarget(
                    damageable,
                    targetCount
                ))
            {
                continue;
            }

            Component targetComponent =
                damageable as Component;

            if (targetComponent == null ||
                Mathf.Abs(
                    targetComponent.transform.position.y -
                    impactPosition.y
                ) > _shockwaveHeightTolerance)
            {
                continue;
            }

            if (targetCount >=
                _shockwaveTargets.Length)
            {
                break;
            }

            _shockwaveTargets[targetCount] =
                damageable;
            targetCount++;

            damageable.OnChargeHit();
            ApplyShockwaveKnockback(
                targetComponent,
                impactPosition
            );
        }

        for (int i = 0; i < targetCount; i++)
        {
            _shockwaveTargets[i] = null;
        }
    }

    public void StopStampTravel()
    {
        _stampHorizontalSpeed = 0f;
    }

    public bool HasReachedStampImpactFrame()
    {
        if (_hasStampAnimationReachedImpact)
        {
            return true;
        }

        if (Animator == null)
        {
            return true;
        }

        AnimatorStateInfo state =
            Animator.GetCurrentAnimatorStateInfo(0);

        if (state.shortNameHash == StampStateHash)
        {
            _hasStampAnimationReachedImpact =
                state.normalizedTime >=
                _stampImpactNormalizedTime;
            return _hasStampAnimationReachedImpact;
        }

        if (!Animator.IsInTransition(0))
        {
            return false;
        }

        AnimatorStateInfo nextState =
            Animator.GetNextAnimatorStateInfo(0);

        _hasStampAnimationReachedImpact =
            nextState.shortNameHash ==
                    StampStateHash &&
                nextState.normalizedTime >=
                    _stampImpactNormalizedTime;

        return _hasStampAnimationReachedImpact;
    }

    public void CancelStamp()
    {
        _stampHorizontalSpeed = 0f;
        HideLandingIndicator();
        RestoreStampTargetCollisions();

        if (Animator != null)
        {
            Animator.ResetTrigger(StampHash);
        }
    }

    public void FaceStampDestination()
    {
        Vector3 direction =
            _stampDestination - Context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            Context.RotateVisualToward(
                direction.normalized
            );
        }
    }

    private bool CanStartStamp()
    {
        if (Time.time < _nextStampTime)
        {
            return false;
        }

        Transform target = Context.GetCurrentTarget();

        if (target == null)
        {
            return false;
        }

        Vector3 difference =
            target.position - Context.Position;
        difference.y = 0f;

        float targetRadius = 0f;
        CharacterController targetController =
            target.GetComponent<CharacterController>();

        if (targetController != null)
        {
            targetRadius = targetController.radius;
        }

        float range =
            _stampTriggerRange +
            Context.CharacterController.radius +
            targetRadius;

        return difference.sqrMagnitude <=
            range * range;
    }

    private void LockStampDestination(
        Transform target)
    {
        Vector3 targetPosition =
            ResolveStampTargetPosition(target);
        Vector3 displacement =
            target != null
                ? targetPosition - Context.Position
                : Vector3.zero;

        displacement.y = 0f;
        displacement =
            Vector3.ClampMagnitude(
                displacement,
                _stampMaximumTravelDistance
            );
        _stampDestination =
            Context.Position + displacement;

        if (_landingIndicator != null)
        {
            _landingIndicator.Show(
                ResolveLandingIndicatorPosition(
                    _stampDestination
                )
            );
        }
    }

    private Vector3 ResolveStampTargetPosition(
        Transform target)
    {
        if (target == null)
        {
            return Context.Position;
        }

        DecoyController decoy =
            target.GetComponentInParent<DecoyController>();

        if (decoy == null)
        {
            return target.position;
        }

        Vector3 approachDirection =
            target.position - Context.Position;
        approachDirection.y = 0f;

        if (approachDirection.sqrMagnitude <= 0.001f)
        {
            approachDirection = transform.forward;
            approachDirection.y = 0f;
        }

        approachDirection.Normalize();

        float kingRadius =
            GetWorldHorizontalRadius(
                Context.CharacterController
            );
        Collider decoyCollider =
            decoy.GetComponent<Collider>();
        float decoyRadius =
            decoyCollider != null
                ? Mathf.Max(
                    decoyCollider.bounds.extents.x,
                    decoyCollider.bounds.extents.z
                )
                : 0f;
        float separation =
            kingRadius +
            decoyRadius +
            _stampDecoyClearance;

        return target.position -
            approachDirection * separation;
    }

    private static float GetWorldHorizontalRadius(
        CharacterController controller)
    {
        if (controller == null)
        {
            return 0f;
        }

        Vector3 scale =
            controller.transform.lossyScale;

        return controller.radius *
            Mathf.Max(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.z)
            );
    }

    private Vector3 ResolveLandingIndicatorPosition(
        Vector3 destination)
    {
        Vector3 rayOrigin =
            destination +
            Vector3.up *
            _landingIndicatorRaycastHeight;
        float rayDistance =
            _landingIndicatorRaycastHeight +
            _landingIndicatorRaycastDistance;

        if (Physics.Raycast(
                rayOrigin,
                Vector3.down,
                out RaycastHit hit,
                rayDistance,
                _landingIndicatorGroundLayers,
                QueryTriggerInteraction.Ignore
            ))
        {
            return hit.point +
                Vector3.up *
                _landingIndicatorSurfaceOffset;
        }

        destination.y =
            Context.Position.y +
            _landingIndicatorSurfaceOffset;
        return destination;
    }

    private void CreateLandingIndicator()
    {
        HideLandingIndicator();

        if (_landingIndicator != null)
        {
            _landingIndicator.Dispose();
        }

        _landingIndicator =
            KingSlimeLandingIndicator.Create(
                name,
                _shockwaveRadius,
                _landingIndicatorCenterRadius,
                _landingIndicatorLineWidth,
                _landingIndicatorPulsePeriod,
                _landingIndicatorColor
            );
    }

    private void HideLandingIndicator()
    {
        if (_landingIndicator != null)
        {
            _landingIndicator.Hide();
        }
    }

    private void IgnoreStampTargetCollisions(
        Transform target)
    {
        RestoreStampTargetCollisions();

        if (target == null ||
            Context.CharacterController == null)
        {
            return;
        }

        Component damageable =
            target.GetComponentInParent<
                IChargeDamageable
            >() as Component;

        if (damageable == null)
        {
            damageable =
                target.GetComponentInChildren<
                    IChargeDamageable
                >() as Component;
        }

        Transform collisionRoot =
            damageable != null
                ? damageable.transform
                : target;

        collisionRoot.GetComponentsInChildren(
            true,
            _ignoredStampTargetColliders
        );

        _stampCollisionSource =
            Context.CharacterController;

        for (int i =
                _ignoredStampTargetColliders.Count - 1;
            i >= 0;
            i--)
        {
            Collider targetCollider =
                _ignoredStampTargetColliders[i];

            if (targetCollider == null ||
                targetCollider == _stampCollisionSource ||
                targetCollider.isTrigger)
            {
                _ignoredStampTargetColliders.RemoveAt(i);
                continue;
            }

            Physics.IgnoreCollision(
                _stampCollisionSource,
                targetCollider,
                true
            );
        }
    }

    private void RestoreStampTargetCollisions()
    {
        if (_stampCollisionSource != null)
        {
            for (int i = 0;
                i < _ignoredStampTargetColliders.Count;
                i++)
            {
                Collider targetCollider =
                    _ignoredStampTargetColliders[i];

                if (targetCollider != null)
                {
                    Physics.IgnoreCollision(
                        _stampCollisionSource,
                        targetCollider,
                        false
                    );
                }
            }
        }

        _ignoredStampTargetColliders.Clear();
        _stampCollisionSource = null;
    }

    private void OnDisable()
    {
        HideLandingIndicator();
    }

    private void OnDestroy()
    {
        RestoreStampTargetCollisions();

        if (_landingIndicator != null)
        {
            _landingIndicator.Dispose();
            _landingIndicator = null;
        }
    }

    private bool ContainsTarget(
        IChargeDamageable target,
        int targetCount)
    {
        for (int i = 0; i < targetCount; i++)
        {
            if (ReferenceEquals(
                    _shockwaveTargets[i],
                    target
                ))
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyShockwaveKnockback(
        Component target,
        Vector3 origin)
    {
        Vector3 direction =
            target.transform.position - origin;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            direction = transform.forward;
            direction.y = 0f;
        }

        PlayerMovement player =
            target.GetComponentInParent<
                PlayerMovement
            >();

        if (player != null)
        {
            player.ApplyKnockback(
                direction,
                _shockwaveKnockbackDistance,
                _shockwaveKnockbackDuration
            );
            return;
        }

        Rigidbody body =
            target.GetComponentInParent<Rigidbody>();

        if (body != null && !body.isKinematic)
        {
            float velocityChange =
                2f *
                _shockwaveKnockbackDistance /
                _shockwaveKnockbackDuration;

            body.AddForce(
                direction.normalized *
                velocityChange,
                ForceMode.VelocityChange
            );
        }
    }
}
