using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 通常スライムの移動・知覚を引き継ぎ、キング専用の通常攻撃とStampを選択する。
/// </summary>
public sealed class KingSlimeBehaviour :
    SlimeBehaviour,
    IEnemyDamageGate,
    IChargeStatePresentation,
    IChargeWindupPresentation
{
    // バリア突破に必要なコンボ数をヒント内で強調するための色（リッチテキスト用）。
    private const string ComboRequirementHighlightColor = "#33F0FF";

    [Header("Normal Attack")]
    [SerializeField, Min(0f)]
    private float _normalHitDelay = 0.35f;
    [SerializeField, Min(0.1f)]
    private float _normalAttackDuration = 1.1f;

    [Header("Boss Barrier")]
    [SerializeField, Min(1)]
    private int _minimumDamageCombo = 3;
    [SerializeField]
    private bool _barrierEnabled = true;
    [SerializeField]
    private GameObject _barrierBlockEffectPrefab;
    [SerializeField]
    private Transform _barrierBlockEffectPoint;
    [SerializeField, Min(0f)]
    private float _blockedHintCooldown = 4f;
    [SerializeField, Min(0.1f)]
    private float _blockedHintDisplayDuration = 4f;
    // バリアに弾かれたことを伝える初撃ヒントだけは長めに出す。
    // この秒数が経過するまでは、続く「Nコンボ以上なら〜」のヒントで上書きしない。
    [SerializeField, Min(0.1f)]
    private float _blockedFirstHintDisplayDuration = 5f;
    [SerializeField, Min(0.1f)]
    private float _blockedHintReminderInterval = 8f;
    [SerializeField, Min(0)]
    private int _blockedHintReminderCount = 2;
    [SerializeField]
    private Texture2D _ihoneHintImage;
    [SerializeField]
    private AudioClip _barrierBlockSound;
    [SerializeField, Range(0f, 2f)]
    private float _barrierBlockSoundVolume = 1.1f;
    [SerializeField]
    private AudioClip _barrierBreakSound;
    [SerializeField, Range(0f, 2f)]
    private float _barrierBreakSoundVolume = 1.6f;
    [SerializeField]
    private Color _barrierBlockColor =
        new Color(0.2f, 0.95f, 1f, 0.85f);
    [SerializeField, Min(0.05f)]
    private float _barrierBlockDuration = 0.32f;

    [Header("Boss Introduction")]
    [SerializeField]
    private bool _bossIntroductionEnabled = true;
    [SerializeField]
    private AudioClip _bossBgm;
    [SerializeField]
    private TMP_FontAsset _bossTitleFont;
    [SerializeField]
    private BoxCollider _battleAreaOverride;
    [SerializeField]
    private LayerMask _battleAreaGroundLayers = ~0;
    [SerializeField]
    private Vector3 _fallbackBattleAreaSize =
        new Vector3(50f, 6f, 50f);

    [Header("Stamp Selection")]
    [SerializeField, Min(0.1f)]
    private float _stampTriggerRange = 8f;
    [SerializeField, Min(0f)]
    private float _stampCooldown = 6f;

    [Header("Charge Selection")]
    [SerializeField]
    private bool _chargeAttackEnabled = true;
    [SerializeField, Min(0f)]
    private float _chargeCooldown = 5f;
    [SerializeField, Range(0f, 1f)]
    private float _chargeChance = 0.35f;
    [SerializeField, Min(0f)]
    private float _chargeTriggerMinRange = 2.5f;
    [SerializeField, Min(0.1f)]
    private float _chargeTriggerMaxRange = 9f;
    [SerializeField, Min(0f)]
    private float _chargeDamagePadding = 0.4f;
    [SerializeField, Range(0.5f, 1f)]
    private float _chargeDamageRadiusScale = 0.82f;
    [SerializeField]
    private LayerMask _chargeDamageLayers = ~0;

    [Header("Charge Telegraph")]
    [SerializeField]
    private GameObject _chargeHopVfxPrefab;
    [SerializeField]
    private Vector3 _chargeHopVfxLocalOffset =
        new Vector3(0f, 0.15f, 0f);
    [SerializeField, Min(0.01f)]
    private float _chargeHopVfxScale = 1.05f;
    [SerializeField]
    private GameObject _chargeWindupVfxPrefab;
    [SerializeField]
    private Vector3 _chargeWindupVfxLocalOffset =
        new Vector3(0f, 0.15f, 0f);
    [SerializeField, Min(0.01f)]
    private float _chargeWindupVfxScale = 0.9f;
    [SerializeField]
    private GameObject _chargeWarningVfxPrefab;
    [SerializeField]
    private Vector3 _chargeWarningVfxLocalOffset =
        new Vector3(0f, 2.45f, 0f);
    [SerializeField, Min(0.01f)]
    private float _chargeWarningVfxScale = 0.65f;

    [Header("Boss Attack Audio")]
    [SerializeField]
    private AudioClip _stampLaunchSound;
    [SerializeField, Range(0f, 2f)]
    private float _stampLaunchSoundVolume = 1.2f;
    [SerializeField]
    private AudioClip _stampImpactSound;
    [SerializeField, Range(0f, 2f)]
    private float _stampImpactSoundVolume = 1.35f;
    [SerializeField]
    private AudioClip _chargeStartSound;
    [SerializeField, Range(0f, 2f)]
    private float _chargeStartSoundVolume = 1.15f;
    [SerializeField]
    private AudioClip _chargeWindupSound;
    [SerializeField, Range(0f, 2f)]
    private float _chargeWindupSoundVolume = 1.6f;

    [Header("Floor Trap Contact Assist")]
    [SerializeField, Min(0.1f)]
    private float _floorTrapSensorRadius = 3.75f;
    [SerializeField, Min(0.1f)]
    private float _floorTrapSensorHeight = 0.9f;
    [SerializeField, Min(0.02f)]
    private float _floorTrapScanInterval = 0.08f;
    [SerializeField]
    private LayerMask _floorTrapSensorLayers = ~0;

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
    private const int MaximumChargeHitColliders = 32;
    private const int MaximumFloorTrapColliders = 32;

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
    private static readonly int IsMovingHash =
        UnityEngine.Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash =
        UnityEngine.Animator.StringToHash("IsAttacking");
    private static readonly int ChargeAnimationStateHash =
        UnityEngine.Animator.StringToHash(
            "Base Layer.body|Slime_attack"
        );

    private readonly Collider[] _shockwaveColliders =
        new Collider[MaximumShockwaveColliders];
    private readonly IChargeDamageable[] _shockwaveTargets =
        new IChargeDamageable[MaximumShockwaveTargets];
    private readonly Collider[] _chargeHitColliders =
        new Collider[MaximumChargeHitColliders];
    private readonly Collider[] _floorTrapColliders =
        new Collider[MaximumFloorTrapColliders];
    private readonly List<Collider>
        _ignoredStampTargetColliders =
            new List<Collider>(4);
    private readonly List<Collider>
        _ignoredPlayerBodyColliders =
            new List<Collider>(8);

    private EnemyController _enemy;
    private KingSlimeNormalAttackState _normalAttackState;
    private KingSlimeStampState _stampState;
    private Vector3 _stampDirection;
    private float _stampHorizontalSpeed;
    private float _nextStampTime;
    private float _nextChargeTime;
    private float _nextBlockedHintTime;
    private int _blockedHintStage;
    // 初撃ヒントを表示し終える時刻（Time.unscaledTime 基準）。
    // これを過ぎるまでは次のヒントを出さず、5秒間の表示を保証する。
    private float _blockedFirstHintEndTime;
    private Coroutine _blockedHintReminderCoroutine;
    // 初撃ヒントの表示が終わるのを待って「Nコンボ以上なら〜」を出すためのコルーチン。
    private Coroutine _delayedFailedComboHintCoroutine;
    private bool _barrierBrokenForCurrentCombo;
    private bool _hasPendingBlockedComboHint;
    private bool _hasStampAnimationReachedImpact;
    private float _nextFloorTrapScanTime;
    private Vector3 _stampDestination;
    private KingSlimeLandingIndicator
        _landingIndicator;
    private Collider _stampCollisionSource;
    private Collider _playerCollisionSource;
    private GameObject _runtimeBattleArea;
    private GameObject _chargeHopVfxInstance;
    private GameObject _chargeWindupVfxInstance;
    private GameObject _chargeWarningVfxInstance;
    private bool _isChargeWindupPresentationActive;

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
    public bool ApplyElementOnBlockedDamage => true;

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

        if (_enemy.ComboTracker != null)
        {
            _enemy.ComboTracker.ComboEnded +=
                HandleBlockedComboEnded;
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

        if (_bossIntroductionEnabled)
        {
            _enemy.SetCombatEnabled(false);
        }

        CreateLandingIndicator();
        CreateBossBattleArea();
    }

    private IEnumerator Start()
    {
        while (_enemy != null &&
            _enemy.PlayerTransform == null)
        {
            yield return null;
        }

        IgnorePlayerBodyCollisions(
            _enemy != null
                ? _enemy.PlayerTransform
                : null
        );
    }

    private void LateUpdate()
    {
        if (_enemy == null ||
            _enemy.IsDead ||
            Time.time < _nextFloorTrapScanTime)
        {
            return;
        }

        _nextFloorTrapScanTime =
            Time.time + _floorTrapScanInterval;
        DetectFloorTrapContacts();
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

        if (CanStartCharge())
        {
            _nextChargeTime =
                Time.time + _chargeCooldown;
            StopMoveAnimation();
            BeginChargeWindupPresentation();
            _enemy.StateMachine.ChangeState(
                _enemy.WindupState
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
        PlayTransient2D(
            _stampLaunchSound,
            _stampLaunchSoundVolume,
            1f
        );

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

        PlayTransient2D(
            _stampImpactSound,
            _stampImpactSoundVolume,
            1f
        );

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

    public bool CanTakeDamage(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        return !_barrierEnabled ||
            combo >= _minimumDamageCombo;
    }

    public void OnDamageBlocked(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        _barrierBrokenForCurrentCombo = false;
        _hasPendingBlockedComboHint = true;
        SpawnBarrierBlockEffect();
        PlayBarrierBlockSound();

        // 初撃の告知は専用の表示時間で出し、実際に表示できたときだけ終了時刻を控える。
        // ここで控えた時刻までは、続く「Nコンボ以上なら〜」のヒントを待たせる。
        if (_blockedHintStage == 0 &&
            ShowBlockedHint(
                "今の一撃、バリアに弾かれた！ コンボをつないで！",
                false,
                _blockedFirstHintDisplayDuration
            ))
        {
            _blockedFirstHintEndTime =
                Time.unscaledTime + _blockedFirstHintDisplayDuration;
        }
    }

    public void OnDamageAccepted(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        if (!_barrierEnabled ||
            combo < _minimumDamageCombo ||
            _barrierBrokenForCurrentCombo)
        {
            return;
        }

        _barrierBrokenForCurrentCombo = true;
        _hasPendingBlockedComboHint = false;
        StopBlockedHintReminders();
        StopDelayedFailedComboHint();
        Vector3 effectPosition =
            transform.position + Vector3.up * 3.5f;
        KingSlimeBarrierBreakVFX.Spawn(
            effectPosition,
            _barrierBlockColor
        );
        PlayBarrierBreakSound();
    }

    public override void DoWindupMovement()
    {
        Transform target = Context.GetCurrentTarget();
        if (target == null)
        {
            Context.ApplyGravityOnly();
            return;
        }

        Vector3 direction =
            target.position - Context.Position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.001f)
        {
            Context.ApplyGravityOnly();
            return;
        }

        direction.Normalize();
        Context.RotateVisualToward(direction);
        Vector3 velocity =
            -direction *
            Context.WindupRetreatSpeed *
            Context.MovementSpeedMultiplier +
            Context.VerticalVelocity;
        Context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public override bool StartCharge()
    {
        Transform target = Context.GetCurrentTarget();
        if (target == null)
        {
            return false;
        }

        Vector3 direction =
            target.position - Context.Position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.001f)
        {
            return false;
        }

        Vector3 verticalVelocity =
            Context.VerticalVelocity;
        verticalVelocity.y =
            Mathf.Min(0f, verticalVelocity.y);
        Context.VerticalVelocity = verticalVelocity;
        Context.ChargeDirection = direction.normalized;
        Context.CurrentChargeSpeed = Context.ChargeSpeed;
        return true;
    }

    public override void DoChargeMovement()
    {
        Context.RotateVisualToward(
            Context.ChargeDirection
        );

        Vector3 velocity =
            Context.ChargeDirection *
            Context.CurrentChargeSpeed *
            Context.MovementSpeedMultiplier +
            Context.VerticalVelocity;
        Context.CharacterController.Move(
            velocity * Time.deltaTime
        );

        DetectChargeContact();
    }

    public override void DoRestMovement(float progress)
    {
        if (_enemy != null && _enemy.HasHitWall())
        {
            Context.CurrentChargeSpeed = 0f;
            Context.ApplyGravityOnly();
            return;
        }

        base.DoRestMovement(progress);
    }

    public void BeginChargeWindupPresentation()
    {
        if (_isChargeWindupPresentationActive)
        {
            return;
        }

        _isChargeWindupPresentationActive = true;
        PlayTransient2D(
            _chargeWindupSound,
            _chargeWindupSoundVolume,
            1f
        );

        Transform anchor = ResolveBarrierAnchor();
        _chargeHopVfxInstance = SpawnAttachedVfx(
            _chargeHopVfxPrefab,
            anchor,
            _chargeHopVfxLocalOffset,
            _chargeHopVfxScale
        );
        _chargeWindupVfxInstance = SpawnAttachedVfx(
            _chargeWindupVfxPrefab,
            anchor,
            _chargeWindupVfxLocalOffset,
            _chargeWindupVfxScale
        );
        _chargeWarningVfxInstance = SpawnAttachedVfx(
            _chargeWarningVfxPrefab,
            anchor,
            _chargeWarningVfxLocalOffset,
            _chargeWarningVfxScale
        );
    }

    public void EndChargeWindupPresentation()
    {
        _isChargeWindupPresentationActive = false;
        DestroyRuntimeVfx(
            ref _chargeHopVfxInstance
        );
        DestroyRuntimeVfx(
            ref _chargeWindupVfxInstance
        );
        DestroyRuntimeVfx(
            ref _chargeWarningVfxInstance
        );
    }

    public void BeginChargePresentation()
    {
        PlayTransient2D(
            _chargeStartSound,
            _chargeStartSoundVolume,
            1.04f
        );

        if (Animator == null)
        {
            return;
        }

        Animator.SetBool(IsMovingHash, false);
        Animator.SetBool(IsAttackingHash, true);
        Animator.CrossFadeInFixedTime(
            ChargeAnimationStateHash,
            0.08f,
            0,
            0f
        );
    }

    public void EndChargePresentation()
    {
        if (Animator != null)
        {
            Animator.SetBool(IsAttackingHash, false);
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

    private bool CanStartCharge()
    {
        if (!_chargeAttackEnabled ||
            Time.time < _nextChargeTime ||
            Random.value > _chargeChance)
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

        float sqrDistance = difference.sqrMagnitude;
        float minRange =
            Mathf.Max(0f, _chargeTriggerMinRange);
        float maxRange =
            Mathf.Max(
                minRange,
                _chargeTriggerMaxRange
            );

        return sqrDistance >= minRange * minRange &&
            sqrDistance <= maxRange * maxRange;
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

        Component targetBody =
            target.GetComponentInParent<DecoyController>();
        if (targetBody == null)
        {
            targetBody =
                target.GetComponentInParent<PlayerMovement>();
        }

        if (targetBody == null)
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
        Collider targetCollider =
            targetBody.GetComponent<Collider>();
        if (targetCollider == null)
        {
            targetCollider =
                targetBody.GetComponentInChildren<Collider>();
        }
        float targetRadius =
            targetCollider != null
                ? Mathf.Max(
                    targetCollider.bounds.extents.x,
                    targetCollider.bounds.extents.z
                )
                : 0f;
        float separation =
            kingRadius +
            targetRadius +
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

    private void SpawnBarrierBlockEffect()
    {
        Transform effectPoint =
            _barrierBlockEffectPoint != null
                ? _barrierBlockEffectPoint
                : ResolveBarrierAnchor();

        Vector3 effectPosition = _barrierBlockEffectPoint != null
            ? effectPoint.position
            : transform.position + Vector3.up * 3.5f;

        KingSlimeBarrierBlockVFX.Spawn(
            effectPosition,
            _barrierBlockColor,
            _barrierBlockDuration
        );

        if (_barrierBlockEffectPrefab == null)
        {
            return;
        }

        GameObject effect = Instantiate(
            _barrierBlockEffectPrefab,
            effectPosition,
            effectPoint.rotation
        );

        ParticleSystem particle =
            effect.GetComponentInChildren<ParticleSystem>();
        float lifetime =
            particle != null
                ? particle.main.duration +
                    particle.main.startLifetime.constantMax
                : 2f;

        Destroy(effect, lifetime);
    }

    private void PlayBarrierBlockSound()
    {
        PlayTransient2D(
            _barrierBlockSound,
            _barrierBlockSoundVolume,
            1f
        );
    }

    private void PlayBarrierBreakSound()
    {
        PlayTransient2D(
            _barrierBreakSound,
            _barrierBreakSoundVolume,
            1.05f
        );

        if (_barrierBlockSound != null &&
            _barrierBlockSound != _barrierBreakSound)
        {
            PlayTransient2D(
                _barrierBlockSound,
                _barrierBreakSoundVolume * 0.55f,
                1.55f
            );
        }
    }

    private static void PlayTransient2D(
        AudioClip clip,
        float volume,
        float pitch)
    {
        if (clip == null || volume <= 0f)
        {
            return;
        }

        GameObject audioObject = new GameObject(
            "KingSlimeOneShotSFX"
        );
        AudioSource source =
            audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.pitch = pitch;
        source.PlayOneShot(
            clip,
            Mathf.Clamp(volume, 0f, 2f)
        );

        float lifetime =
            clip.length /
            Mathf.Max(0.1f, Mathf.Abs(pitch)) +
            0.2f;
        Object.Destroy(audioObject, lifetime);
    }

    private static GameObject SpawnAttachedVfx(
        GameObject prefab,
        Transform parent,
        Vector3 localOffset,
        float scale)
    {
        if (prefab == null || parent == null)
        {
            return null;
        }

        GameObject instance = Instantiate(
            prefab,
            parent,
            false
        );
        instance.transform.localPosition = localOffset;
        instance.transform.localScale *=
            Mathf.Max(0.01f, scale);
        return instance;
    }

    private static void DestroyRuntimeVfx(
        ref GameObject instance)
    {
        if (instance != null)
        {
            Destroy(instance);
            instance = null;
        }
    }

    private void DetectChargeContact()
    {
        if (_enemy == null ||
            _enemy.HasHitWall() ||
            Context.CharacterController == null)
        {
            return;
        }

        CharacterController controller =
            Context.CharacterController;
        Bounds bounds = controller.bounds;
        float baseRadius = Mathf.Max(
            bounds.extents.x,
            bounds.extents.z
        );
        float radius = Mathf.Max(
            0.1f,
            baseRadius * _chargeDamageRadiusScale +
            _chargeDamagePadding
        );
        float segmentHalfHeight = Mathf.Max(
            0f,
            bounds.extents.y - radius
        );
        Vector3 bottom =
            bounds.center -
            Vector3.up * segmentHalfHeight;
        Vector3 top =
            bounds.center +
            Vector3.up * segmentHalfHeight;

        int hitCount = Physics.OverlapCapsuleNonAlloc(
            bottom,
            top,
            radius,
            _chargeHitColliders,
            _chargeDamageLayers,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _chargeHitColliders[i];
            _chargeHitColliders[i] = null;
            if (_enemy.TryApplyChargeDamage(hit))
            {
                return;
            }
        }
    }

    private void DetectFloorTrapContacts()
    {
        if (Context == null ||
            Context.CharacterController == null)
        {
            return;
        }

        float radius = Mathf.Max(
            0.1f,
            _floorTrapSensorRadius
        );
        float height = Mathf.Max(
            0.1f,
            _floorTrapSensorHeight
        );
        Vector3 center =
            Context.Position +
            Vector3.up * (height * 0.5f);
        Vector3 halfExtents = new Vector3(
            radius,
            height * 0.5f,
            radius
        );

        int hitCount = Physics.OverlapBoxNonAlloc(
            center,
            halfExtents,
            _floorTrapColliders,
            Quaternion.identity,
            _floorTrapSensorLayers,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _floorTrapColliders[i];
            _floorTrapColliders[i] = null;
            if (hit == null)
            {
                continue;
            }

            TrapInstance trap =
                hit.GetComponentInParent<TrapInstance>();
            if (trap == null ||
                trap.Surface !=
                    TrapInstance.PlacementSurface.Floor)
            {
                continue;
            }

            ITrapArmingTarget trapTarget =
                hit.GetComponentInParent<ITrapArmingTarget>();
            if (trapTarget == null)
            {
                trapTarget =
                    trap.GetComponentInChildren<
                        ITrapArmingTarget
                    >();
            }

            trapTarget?.ForceActivateForOverlappingEnemy(
                Context.CharacterController
            );
        }
    }

    private void CreateBossBattleArea()
    {
        if (!_bossIntroductionEnabled ||
            _enemy == null ||
            _runtimeBattleArea != null)
        {
            return;
        }

        Bounds areaBounds = ResolveBattleAreaBounds();
        _runtimeBattleArea = new GameObject(
            $"{name}_BossBattleArea"
        );
        BoxCollider areaCollider =
            _runtimeBattleArea.AddComponent<BoxCollider>();
        areaCollider.isTrigger = true;

        KingSlimeBossBattleTrigger trigger =
            _runtimeBattleArea.AddComponent<
                KingSlimeBossBattleTrigger
            >();
        trigger.Configure(
            _enemy,
            _bossBgm,
            _bossTitleFont,
            areaBounds
        );
    }

    private Bounds ResolveBattleAreaBounds()
    {
        CameraFixedAreaTrigger[] fixedAreas =
            FindObjectsByType<CameraFixedAreaTrigger>(
                FindObjectsSortMode.None
            );
        foreach (CameraFixedAreaTrigger fixedArea in fixedAreas)
        {
            Bounds bounds = fixedArea.AreaBounds;
            if (transform.position.x >= bounds.min.x &&
                transform.position.x <= bounds.max.x &&
                transform.position.z >= bounds.min.z &&
                transform.position.z <= bounds.max.z)
            {
                fixedArea.SetCameraControlEnabled(false);
                if (_battleAreaOverride != null)
                {
                    return _battleAreaOverride.bounds;
                }

                bounds.center = new Vector3(
                    bounds.center.x,
                    transform.position.y + 2f,
                    bounds.center.z
                );
                bounds.size = new Vector3(
                    bounds.size.x,
                    Mathf.Max(6f, bounds.size.y),
                    bounds.size.z
                );
                return bounds;
            }
        }

        if (_battleAreaOverride != null)
        {
            return _battleAreaOverride.bounds;
        }

        RaycastHit[] hits = Physics.RaycastAll(
            transform.position + Vector3.up * 12f,
            Vector3.down,
            40f,
            _battleAreaGroundLayers,
            QueryTriggerInteraction.Ignore
        );
        System.Array.Sort(
            hits,
            (left, right) =>
                left.distance.CompareTo(right.distance)
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            Bounds bounds = hit.collider.bounds;
            Renderer floorRenderer =
                hit.collider.GetComponentInChildren<Renderer>();
            if (floorRenderer == null)
            {
                floorRenderer =
                    hit.collider.GetComponentInParent<Renderer>();
            }
            if (floorRenderer != null)
            {
                bounds.Encapsulate(floorRenderer.bounds);
            }

            if (bounds.size.x >= 12f &&
                bounds.size.z >= 12f)
            {
                bounds.center = new Vector3(
                    bounds.center.x,
                    transform.position.y + 2f,
                    bounds.center.z
                );
                bounds.size = new Vector3(
                    bounds.size.x,
                    Mathf.Max(6f, bounds.size.y),
                    bounds.size.z
                );
                return bounds;
            }
        }

        Vector3 fallbackSize = new Vector3(
            Mathf.Max(12f, _fallbackBattleAreaSize.x),
            Mathf.Max(4f, _fallbackBattleAreaSize.y),
            Mathf.Max(12f, _fallbackBattleAreaSize.z)
        );
        return new Bounds(
            transform.position + Vector3.up * 2f,
            fallbackSize
        );
    }

    private Transform ResolveBarrierAnchor()
    {
        if (_enemy != null)
        {
            return _enemy.VisualRoot;
        }

        return transform;
    }

    private void HandleBlockedComboEnded(int endedCombo)
    {
        if (!_hasPendingBlockedComboHint)
        {
            return;
        }

        _hasPendingBlockedComboHint = false;
        if (!_barrierEnabled ||
            _barrierBrokenForCurrentCombo ||
            endedCombo >= _minimumDamageCombo ||
            _enemy == null ||
            _enemy.IsDead)
        {
            return;
        }

        ShowFailedComboHint(true);
        StartBlockedHintReminders();
    }

    private void ShowFailedComboHint(
        bool ignoreCooldown = false)
    {
        // 初撃ヒントの表示時間が残っている間は上書きせず、終わってから改めて出す。
        if (Time.unscaledTime < _blockedFirstHintEndTime)
        {
            if (_delayedFailedComboHintCoroutine == null)
            {
                _delayedFailedComboHintCoroutine =
                    StartCoroutine(
                        DelayedFailedComboHintRoutine(ignoreCooldown)
                    );
            }

            return;
        }

        ShowBlockedHint(
            BuildFailedComboHintText(),
            ignoreCooldown
        );
    }

    /// <summary>
    /// 初撃ヒントを出し終えるのを待ってから、コンボ条件のヒントを表示する。
    /// 待機中にバリアを抜けた・ボスが倒れた場合は、案内が不要になるため表示しない。
    /// </summary>
    private IEnumerator DelayedFailedComboHintRoutine(
        bool ignoreCooldown)
    {
        // 待ち時間が可変のため WaitForSeconds は使わず、経過時刻の判定だけで待つ。
        while (Time.unscaledTime < _blockedFirstHintEndTime)
        {
            yield return null;
        }

        _delayedFailedComboHintCoroutine = null;

        if (!_barrierEnabled ||
            _barrierBrokenForCurrentCombo ||
            _enemy == null ||
            _enemy.IsDead)
        {
            yield break;
        }

        ShowBlockedHint(
            BuildFailedComboHintText(),
            ignoreCooldown
        );
    }

    private void StopDelayedFailedComboHint()
    {
        if (_delayedFailedComboHintCoroutine == null)
        {
            return;
        }

        StopCoroutine(_delayedFailedComboHintCoroutine);
        _delayedFailedComboHintCoroutine = null;
    }

    /// <summary>
    /// バリア突破に必要なコンボ数を強調したヒント文を組み立てる。
    /// </summary>
    private string BuildFailedComboHintText()
    {
        return $"<color={ComboRequirementHighlightColor}>" +
            $"{_minimumDamageCombo}コンボ以上</color>なら、\n" +
            "ボスのバリアを貫通してダメージを与えられるはず！";
    }

    /// <summary>
    /// バリア関連のヒントを表示する。実際に表示したかどうかを返す。
    /// </summary>
    /// <param name="displayDuration">
    /// 表示時間。0以下なら既定の <see cref="_blockedHintDisplayDuration"/> を使う。
    /// </param>
    private bool ShowBlockedHint(
        string text,
        bool ignoreCooldown = false,
        float displayDuration = 0f)
    {
        if (!ignoreCooldown &&
            Time.unscaledTime < _nextBlockedHintTime)
        {
            return false;
        }

        _nextBlockedHintTime =
            Time.unscaledTime + _blockedHintCooldown;

        _blockedHintStage++;
        return IhoneHint.Show(
            text,
            displayDuration > 0f
                ? displayDuration
                : _blockedHintDisplayDuration,
            _ihoneHintImage
        );
    }

    private void StartBlockedHintReminders()
    {
        if (_blockedHintReminderCoroutine != null ||
            _blockedHintReminderCount <= 0)
        {
            return;
        }

        _blockedHintReminderCoroutine =
            StartCoroutine(BlockedHintReminderRoutine());
    }

    private IEnumerator BlockedHintReminderRoutine()
    {
        for (int i = 0; i < _blockedHintReminderCount; i++)
        {
            yield return new WaitForSecondsRealtime(
                _blockedHintReminderInterval
            );

            if (!_barrierEnabled ||
                _barrierBrokenForCurrentCombo ||
                _enemy == null ||
                _enemy.IsDead)
            {
                break;
            }

            if (_enemy.ComboTracker != null &&
                _enemy.ComboTracker.CurrentCombo > 0)
            {
                continue;
            }

            ShowFailedComboHint();
        }

        _blockedHintReminderCoroutine = null;
    }

    private void StopBlockedHintReminders()
    {
        if (_blockedHintReminderCoroutine == null)
        {
            return;
        }

        StopCoroutine(_blockedHintReminderCoroutine);
        _blockedHintReminderCoroutine = null;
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

        Transform player =
            _enemy != null
                ? _enemy.PlayerTransform
                : null;
        if (player != null &&
            (target == player ||
                target.IsChildOf(player) ||
                player.IsChildOf(target)))
        {
            IgnorePlayerBodyCollisions(player);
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

    private void IgnorePlayerBodyCollisions(
        Transform player)
    {
        if (player == null ||
            Context.CharacterController == null ||
            _ignoredPlayerBodyColliders.Count > 0)
        {
            return;
        }

        _playerCollisionSource =
            Context.CharacterController;
        player.GetComponentsInChildren(
            true,
            _ignoredPlayerBodyColliders
        );

        for (int i =
                _ignoredPlayerBodyColliders.Count - 1;
            i >= 0;
            i--)
        {
            Collider playerCollider =
                _ignoredPlayerBodyColliders[i];
            if (playerCollider == null ||
                playerCollider.isTrigger ||
                playerCollider == _playerCollisionSource)
            {
                _ignoredPlayerBodyColliders.RemoveAt(i);
                continue;
            }

            Physics.IgnoreCollision(
                _playerCollisionSource,
                playerCollider,
                true
            );
        }
    }

    private void RestorePlayerBodyCollisions()
    {
        if (_playerCollisionSource != null)
        {
            for (int i = 0;
                i < _ignoredPlayerBodyColliders.Count;
                i++)
            {
                Collider playerCollider =
                    _ignoredPlayerBodyColliders[i];
                if (playerCollider != null)
                {
                    Physics.IgnoreCollision(
                        _playerCollisionSource,
                        playerCollider,
                        false
                    );
                }
            }
        }

        _ignoredPlayerBodyColliders.Clear();
        _playerCollisionSource = null;
    }

    private void OnDisable()
    {
        _hasPendingBlockedComboHint = false;
        StopBlockedHintReminders();
        StopDelayedFailedComboHint();
        HideLandingIndicator();
        EndChargeWindupPresentation();
    }

    private void OnDestroy()
    {
        if (_enemy != null && _enemy.ComboTracker != null)
        {
            _enemy.ComboTracker.ComboEnded -=
                HandleBlockedComboEnded;
        }

        RestoreStampTargetCollisions();
        RestorePlayerBodyCollisions();
        EndChargeWindupPresentation();

        if (_landingIndicator != null)
        {
            _landingIndicator.Dispose();
            _landingIndicator = null;
        }

        if (_runtimeBattleArea != null)
        {
            Destroy(_runtimeBattleArea);
            _runtimeBattleArea = null;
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
