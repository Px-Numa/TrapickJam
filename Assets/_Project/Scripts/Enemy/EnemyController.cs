using System;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyController : MonoBehaviour, IEnemyContext
{

    [SerializeField] private float _detectionRange = 8.0f;     // プレイヤーを検知する半径距離
    [SerializeField, Min(1f)] private float _chaseRangeMultiplier = 1f;
    [SerializeField] private float _windupDuration = 0.7f;      // 溜め（後退）の継続時間（秒）
    [SerializeField] protected float _windupRetreatSpeed = 1.7f;  // 溜め中の後退速度（プレイヤーと逆方向へ）
    [SerializeField] protected float _chargeSpeed = 12.0f;        // 突進速度
    [SerializeField] private float _chargeDuration = 0.5f;      // 突進の最大持続時間
    [Min(0.01f)][SerializeField] private float _brakeDuration = 1.2f; // 突進後のブレーキ時間
    [SerializeField] protected float _discoveryHopForce = 5.0f;   // プレイヤーを発見した瞬間のジャンプ力
    [SerializeField] private float _hopMinDuration = 0.2f;      // ジャンプ後に着地判定を始めるまでの最低待機時間
    [SerializeField] private float _turnSpeed = 10.0f;          // プレイヤー方向への回転速度
    [SerializeField] private float _stunDuration = 2.0f;
    [SerializeField] private Transform _visualRoot;              // 見た目のルートTransform（回転はこちらに適用する）
    [SerializeField] private int _maxHp = 150;                     // 最大HP
    [SerializeField] private ElementDefinition[] _weaknesses = { }; // 弱点属性リスト
    [SerializeField] private int _weaknessMultiplier = 2;          // 弱点属性のダメージ倍率
    [SerializeField] private float _attackRange = 1.5f;
    [SerializeField] private float _rigidbodyPushPower = 2.0f;      // 接触した動かせるオブジェクト（デコイ等）を押し出す目標速度（体当たりは少し強め。Inspectorで微調整可）

    public float HpRatio => _maxHp > 0 ? Mathf.Clamp01((float)_currentHp / _maxHp) : 0f;
    public bool IsDead => _isDead;
    public ComboTracker ComboTracker => _comboTracker;
    public EnemyStateMachine StateMachine { get; private set; }

    public float HopMinDuration => _hopMinDuration;
    public float WindupDuration => _windupDuration;
    public float ChargeDuration => _chargeDuration;
    public float BrakeDuration => _brakeDuration;
    public float StunDuration => _stunDuration;
    public float AttackRange => _attackRange;
    public float CurrentStunDuration
    {
        get { return _currentStunDuration; }
    }

    float IEnemyContext.AttackRange
    {
        get => _attackRange;
    }

    public LaunchedState LaunchedState { get; private set; }

    // 見た目のルート Transform。残像エフェクト（EnemyAfterimageVFX）が本体モデルの
    // Renderer をこの配下から拾うために公開する。未設定なら自身の transform を返す。
    public Transform VisualRoot => _visualRoot != null ? _visualRoot : transform;

    public event Action OnDamaged;
    // プレイヤーが設置したトラップ由来のダメージを受け、かつ生存しているときだけ発火する。
    // 「トラップを踏んだときだけ」の演出（被弾残像 EnemyAfterimageVFX）が購読する。
    public event Action OnTrapDamaged;
    public event Action OnDied;
    public static event Action<EnemyController> OnAnyEnemyDied;

    public IdleState IdleState { get; private set; }
    public HopState HopState { get; private set; }
    public WindupState WindupState { get; private set; }
    public ChargeState ChargeState { get; private set; }
    public RestState RestState { get; private set; }
    public StunnedState StunnedState { get; private set; }
    public DiscoveryPauseState DiscoveryPauseState
    {
        get;
        private set;
    }
    public PatrolState PatrolState { get; private set; }
    public EnemyPatrol Patrol { get; private set; }

    private int _currentHp;
    protected CharacterController _characterController;
    protected Transform _playerTransform;
    private ComboTracker _comboTracker;
    private EnemyElementStatus _elementStatus;
    private IEnemyDamageGate _damageGate;
    private bool _combatEnabled = true;

    // コンボ数からダメージ倍率を引くテーブル。全敵で共有するため Resources から一度だけ読み込む。
    // 敵プレハブごとに参照を持たせるとドリフトするため、静的にキャッシュして単一情報源とする。
    private static ComboDamageTable _comboDamageTable;
    // 上記テーブルのアセット名（Resources 直下、拡張子なし）。
    private const string ComboDamageTableResourceName = "ComboDamageTable";
    protected Vector3 _verticalVelocity;
    private bool _pendingStun = false;
    private float _pendingStunDuration = 0f;
    private float _currentStunDuration;
    protected Vector3 _chargeDirection;   // 突進開始時に確定した進行方向（途中で変化しない）
    protected float _currentChargeSpeed;  // 突進中の現在速度（ブレーキ時に0へ向けて減衰させる）
    private bool _chargeHitWall;        // 突進中に壁へ衝突したことを示すフラグ
    private IEnemyMovement _currentMovement; // Launched 状態で使用する移動処理オブジェクト
    private DecoyController _trackedDecoy;
    private DecoyController _evaluatedDecoy;
    private float _lastDecoyVisibleTime = float.NegativeInfinity;
    private int _decoyEvaluationFrame = -1;

    private bool _isDead;
    private bool _suppressNextDamageFeedback;
    // 吹っ飛び中の敵に掛かる重力加速度（m/s²）。
    // 吹っ飛び予告線（LaunchMovement.PredictHorizontalDistance）が放物運動の射程計算に参照するため、
    // 重力定数の単一情報源としてここで public 公開する（マジックナンバーの二重定義を避ける）。
    public const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;


    public SlimeAttackState SlimeAttackState { get; private set; }

    public GolemAttackState GolemAttackState { get; private set; }

    EnemyStateMachine IEnemyContext.StateMachine
    {
        get => StateMachine;
    }

    SlimeAttackState IEnemyContext.SlimeAttackState
    {
        get => SlimeAttackState;
    }

    HopState IEnemyContext.HopState
    {
        get => HopState;
    }

    IdleState IEnemyContext.IdleState
    {
        get => IdleState;
    }

    Vector3 IEnemyContext.Position
    {
        get => transform.position;
    }

    public bool IsPlayerInRange()
    {
        return IsPlayerWithinRange(_detectionRange);
    }

    public virtual bool IsChaseTargetInRange()
    {
        if (GetTrackedDecoy() != null)
        {
            return true;
        }

        return IsPlayerInChaseRange();
    }

    public bool IsPlayerInChaseRange()
    {
        return IsPlayerWithinRange(
            _detectionRange * _chaseRangeMultiplier
        );
    }

    private bool IsPlayerWithinRange(float range)
    {
        if (_playerTransform == null)
        {
            return false;
        }

        Vector3 toPlayer =
            _playerTransform.position - transform.position;

        toPlayer.y = 0f;

        return toPlayer.sqrMagnitude <= range * range;
    }

    public bool IsTargetInRange()
    {
        if (GetTrackedDecoy() != null)
        {
            return true;
        }

        return IsPlayerInRange();
    }

    public virtual bool IsActivationTargetInRange()
    {
        return IsTargetInRange();
    }

    public Transform GetCurrentTarget()
    {
        DecoyController decoy = GetTrackedDecoy();

        if (decoy != null)
        {
            return decoy.transform;
        }

        return _playerTransform;
    }

    private DecoyController GetTrackedDecoy()
    {
        // 再配置で同フレーム中に無効化された旧デコイは、キャッシュせず直ちに再評価する。
        if (_decoyEvaluationFrame == Time.frameCount
            && (_evaluatedDecoy == null || _evaluatedDecoy.isActiveAndEnabled))
        {
            return _evaluatedDecoy;
        }

        _decoyEvaluationFrame = Time.frameCount;
        _evaluatedDecoy = EvaluateDecoyTarget();
        return _evaluatedDecoy;
    }

    private DecoyController EvaluateDecoyTarget()
    {
        Vector3 sightOrigin = _characterController != null
            ? _characterController.bounds.center
            : transform.position + Vector3.up;

        if (_trackedDecoy != null && _trackedDecoy.isActiveAndEnabled)
        {
            if (_trackedDecoy.IsWithinReleaseRange(transform.position))
            {
                if (_trackedDecoy.HasLineOfSightFrom(sightOrigin))
                {
                    _lastDecoyVisibleTime = Time.time;
                    return _trackedDecoy;
                }

                if (Time.time - _lastDecoyVisibleTime <= _trackedDecoy.LostSightGraceTime)
                {
                    return _trackedDecoy;
                }
            }

        }

        _trackedDecoy = null;

        DecoyController detectedDecoy = DecoyController.GetNearestDetectable(sightOrigin);
        if (detectedDecoy != null)
        {
            _trackedDecoy = detectedDecoy;
            _lastDecoyVisibleTime = Time.time;
        }

        return _trackedDecoy;
    }

    public IEnemyBehaviour Behaviour
    {
        get;
        private set;
    }

    protected virtual void CreateStates()
    {
        IdleState = new IdleState(this);
        HopState = new HopState(this);
        WindupState = new WindupState(this);
        ChargeState = new ChargeState(this);
        RestState = new RestState(this);

        LaunchedState = new LaunchedState(this);
        StunnedState = new StunnedState(this);
        DiscoveryPauseState =
            new DiscoveryPauseState(this);

        Patrol = GetComponent<EnemyPatrol>();

        if (Patrol != null && Patrol.isActiveAndEnabled)
        {
            Patrol.Initialize(this);
            PatrolState =
                new PatrolState(this, Patrol);
        }

        SlimeAttackState = new SlimeAttackState(this);
        GolemAttackState = new GolemAttackState(this);
    }

    public bool TryStartPatrol()
    {
        if (Patrol == null ||
            PatrolState == null ||
            !Patrol.TryPreparePatrol())
        {
            return false;
        }

        StateMachine.ChangeState(PatrolState);
        return true;
    }

    protected virtual void Awake()
    {
        _characterController =
    GetComponent<CharacterController>();

        _comboTracker =
            GetComponent<ComboTracker>();

        _damageGate =
            GetComponent<IEnemyDamageGate>();

        // 属性状態の付与・反応判定を行うコンポーネント（任意）。Update 等のホットパスで取得しないようキャッシュする。
        _elementStatus =
            GetComponent<EnemyElementStatus>();
        if (_elementStatus == null)
        {
            _elementStatus = gameObject.AddComponent<EnemyElementStatus>();
        }

        _currentHp = _maxHp;

        Behaviour =
            GetComponent<IEnemyBehaviour>();

        if (Behaviour == null)
        {
            Debug.LogError(
                $"[EnemyController] {name} に IEnemyBehaviour が付与されていません。",
                this
            );

            enabled = false;
            return;
        }

        Behaviour.Initialize(this);

        CreateStates();

        StateMachine =
            new EnemyStateMachine();

        StateMachine.ChangeState(
            IdleState
        );
    }

    public void InitializeHealth(int maxHp)
    {
        _maxHp = Mathf.Max(1, maxHp);
        _currentHp = _maxHp;
        _isDead = false;
        OnDamaged?.Invoke();
    }

    private void Start()
    {
        PlayerMovement playerMovement = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            _playerTransform = playerMovement.transform;
        }
        else
        {
            Debug.LogWarning("[EnemyController] PlayerMovementが見つかりませんでした。");
        }
    }

    private void Update()
    {
        UpdateGravity();

        if (!_combatEnabled)
        {
            ApplyGravityOnly();
            return;
        }

        // インベントリ表示中などゲームプレイがロックされている間は、思考・行動を停止して重力のみ適用する。
        if (GameplayLock.IsLocked)
        {
            ApplyGravityOnly();
            return;
        }

        StateMachine.Tick();
    }

    public void SetCombatEnabled(bool enabled)
    {
        _combatEnabled = enabled;
        if (!enabled)
        {
            StopMovement();
            Behaviour?.StopMoveAnimation();
        }
    }

    private void UpdateGravity()
    {
        if (_characterController.isGrounded && _verticalVelocity.y < 0.0f)
        {
            _verticalVelocity.y = GroundedGravity;
        }
        _verticalVelocity.y += Gravity * Time.deltaTime;
    }

    public void ApplyGravityOnly()
    {
        _characterController.Move(_verticalVelocity * Time.deltaTime);
    }

    public void DoStunnedMovement()
    {
        ApplyGravityOnly();
    }

    // combo はこのダメージを与えたヒットのコンボ数（1始まり）。
    // 0（既定）を渡すとコンボ倍率はかからない。コンボと無関係なダメージ源はこの既定を使う。
    // コンボ倍率と弱点倍率は掛け算で重なる（例：3コンボ×弱点2倍 = 1.7×2 = 3.4倍）。
    // fromTrap はプレイヤーが設置したトラップ由来のダメージかどうか。true のとき生存していれば
    // OnTrapDamaged を発火する（被弾残像など「トラップを踏んだとき限定」の演出用）。
    // スパイクなどトラップ以外のダメージ源は既定の false を使う。
    // ignoreDamageGate は炎上・感電など、成立済みの属性反応が生む二次ダメージ専用。
    public bool TakeDamage(
        int amount,
        ElementDefinition element = null,
        int combo = 0,
        bool fromTrap = false,
        ElementalHitContext elementalContext = null,
        bool ignoreDamageGate = false)
    {
        if (_isDead || amount <= 0)
        {
            return false;
        }

        if (!ignoreDamageGate &&
            _damageGate != null &&
            !_damageGate.CanTakeDamage(
                amount,
                element,
                combo,
                fromTrap,
                elementalContext))
        {
            _damageGate.OnDamageBlocked(
                amount,
                element,
                combo,
                fromTrap,
                elementalContext);
            return false;
        }

        if (!ignoreDamageGate)
        {
            _damageGate?.OnDamageAccepted(
                amount,
                element,
                combo,
                fromTrap,
                elementalContext);
        }

        float comboMultiplier = GetComboMultiplier(combo);
        float weaknessMultiplier = IsWeakTo(element) ? _weaknessMultiplier : 1f;

        // 端数は四捨五入。倍率はいずれも1以上のため、finalDamage は元の amount を下回らない。
        int finalDamage = Mathf.RoundToInt(amount * comboMultiplier * weaknessMultiplier);

        _currentHp -= finalDamage;


        OnDamaged?.Invoke();

        // 属性攻撃の処理は死亡判定より前に行う。
        // これにより、致死ダメージで敵を倒しきった場合でも属性反応（スコア加算・効果音）が発動する。
        // また将来「HP0でも即死せず一定時間点滅してから消滅」する仕様にした際、
        // 死亡演出の開始時点で属性状態が付与済みになる（点滅中に属性状態を反映できる）。
        // 反応の固定ダメージ／DoT は element を渡さずに TakeDamage を呼ぶため、ここへ再入して二重発火することはない。
        // Die() は _isDead ガード付きのため、反応のバーストが先に倒しても二重死亡にはならない。
        if (element != null)
        {
            elementalContext ??= new ElementalHitContext(
                amount,
                combo,
                fromTrap,
                element);
            _elementStatus?.ApplyElementalHit(
                element,
                elementalContext);
        }

        if (_currentHp <= 0)
        {
            Die();
            return true;
        }

        // 死亡時は GameObject が破棄されるため、生存している場合のみ被弾アニメーションを再生する。
        // Behaviour 側が対応していない敵（ChargerBehaviour）では空実装のため何も起きない。
        Behaviour?.PlayHitAnimation();

        // トラップ被弾かつ生存時のみ、トラップ専用の被弾通知を出す（残像などの起点）。
        if (fromTrap)
        {
            OnTrapDamaged?.Invoke();
        }

        return true;
    }

    public void ApplyStun(float duration)
    {
        if (StateMachine.CurrentState == LaunchedState)
        {
            _pendingStun = true;
            _pendingStunDuration = duration;
            return;
        }

        _currentStunDuration = duration;

        StateMachine.ChangeState(
            StunnedState
        );
    }

    public bool ConsumePendingStun(out float duration)
    {
        if (_pendingStun)
        {
            duration = _pendingStunDuration;

            _pendingStun = false;
            _pendingStunDuration = 0f;

            return true;
        }

        duration = 0f;
        return false;
    }

    public void StopMovement()
    {
        _currentChargeSpeed = 0f;
    }

    // 指定コンボ数に対応するダメージ倍率を返す。
    // combo が0以下（コンボ情報なし）のときは等倍。テーブル未設定時も等倍にフォールバックする。
    private float GetComboMultiplier(int combo)
    {
        if (combo <= 0)
        {
            return 1f;
        }

        if (_comboDamageTable == null)
        {
            _comboDamageTable = Resources.Load<ComboDamageTable>(ComboDamageTableResourceName);

            if (_comboDamageTable == null)
            {
                Debug.LogWarning(
                    $"[EnemyController] Resources/{ComboDamageTableResourceName} が見つからないため、" +
                    "コンボによるダメージ倍率を適用しません（等倍で処理します）。"
                );

                return 1f;
            }
        }

        return _comboDamageTable.GetMultiplier(combo);
    }

    private bool IsWeakTo(ElementDefinition element)
    {
        if (element == null) return false;
        foreach (ElementDefinition w in _weaknesses) if (w == element) return true;
        return false;
    }

    public void SuppressNextDamageFeedback()
    {
        _suppressNextDamageFeedback = true;
    }

    public bool ConsumeSuppressNextDamageFeedback()
    {
        bool suppress = _suppressNextDamageFeedback;
        _suppressNextDamageFeedback = false;
        return suppress;
    }

    private void Die()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        OnAnyEnemyDied?.Invoke(this);
        OnDied?.Invoke();
        Destroy(gameObject);
    }

    // 敵を指定ワールド座標へ瞬間移動させる（トラップ被弾時にトラップ中央へ揃える用途）。
    // CharacterController が有効なまま transform.position を書き換えると、
    // 内部キャッシュ位置との食い違いで次の Move 時に位置が巻き戻るため、一時的に無効化してから移動する。
    // （同パターンの既存実装: TutorialController.TeleportPlayer）
    public void WarpTo(Vector3 destination)
    {
        _characterController.enabled = false;
        transform.position = destination;
        _characterController.enabled = true;

        // Project Settings の AutoSyncTransforms が無効（DynamicsManager.m_AutoSyncTransforms: 0）のため、
        // 直後の物理処理（吹っ飛び移動や物理クエリ）が古い位置を参照しないよう明示的に同期する
        Physics.SyncTransforms();
    }

    public void BeginExternalMovement(
    IEnemyMovement movement,
    float minAirTime = 0f)
    {
        _currentMovement = movement;

        _currentMovement.OnBegin(
            ref _verticalVelocity
        );

        LaunchedState.Setup(minAirTime);

        StateMachine.ChangeState(
            LaunchedState
        );
    }

    public void RotateVisualToward(Vector3 direction)
    {
        Transform target = _visualRoot != null ? _visualRoot : transform;
        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        target.rotation = Quaternion.Slerp(
            target.rotation,
            targetRotation,
            _turnSpeed * Time.deltaTime
        );
    }

    public void FaceVisualTowardImmediate(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.001f)
        {
            return;
        }

        Transform target = _visualRoot != null
            ? _visualRoot
            : transform;
        target.rotation = Quaternion.LookRotation(
            direction.normalized,
            Vector3.up
        );
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        RigidbodyPushUtil.Push(hit, _rigidbodyPushPower);

        if (StateMachine.CurrentState != ChargeState)
        {
            return;
        }

        // 床・天井（法線がほぼ上下）は無視し、壁状の衝突のみを対象とする。
        if (Mathf.Abs(hit.normal.y) >= 0.5f) return;

        if (TryApplyChargeDamage(hit.collider))
        {
            return;
        }

        _chargeHitWall = true;
    }

    public bool TryApplyChargeDamage(Component target)
    {
        if (_chargeHitWall || target == null)
        {
            return false;
        }

        Transform targetTransform = target.transform;
        if (targetTransform == transform ||
            targetTransform.IsChildOf(transform))
        {
            return false;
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
            return false;
        }

        _chargeHitWall = true;
        damageable.OnChargeHit();
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _detectionRange);
    }

    public bool DoLaunchMovement()
    {
        if (_currentMovement == null)
        {
            return true;
        }

        return _currentMovement.UpdateMovement(
            _characterController,
            ref _verticalVelocity,
            _characterController.isGrounded,
            Time.deltaTime
        );
    }

    public void ForceStun(float duration)
    {
        _currentStunDuration = duration;

        StateMachine.ChangeState(
            StunnedState
        );
    }

    /// <summary>
    /// 吹っ飛び中であっても、その場で即座に拘束する。
    ///
    /// 通常の <see cref="ApplyStun"/> は吹っ飛び中の敵に対してスタンを予約扱いにし、
    /// 着地してから拘束する。これは「吹っ飛ばして、落ちた先で目を回す」表現のためだが、
    /// トラバサミのように「触れた位置で捕らえる」トラップでは、
    /// ワープでトラップ中央へ寄せても飛行が継続して位置を上書きしてしまう。
    ///
    /// そのため、飛行を打ち切って現在位置で拘束する経路を用意する。
    /// 呼び出し側はこの直前に敵を目的の位置へワープさせておくこと。
    /// </summary>
    public void StunAtCurrentPosition(float duration)
    {
        // 着地時にもう一度拘束されないよう、予約済みスタンを破棄する
        _pendingStun = false;
        _pendingStunDuration = 0f;

        // 吹っ飛びの移動処理と残存速度を打ち切る。
        // これを消さないと、拘束中の重力適用で残った上方向の速度が効いて
        // ワープさせた位置から浮き上がってしまう
        _currentMovement = null;
        _verticalVelocity = Vector3.zero;

        ForceStun(duration);
    }

    public void ReserveStun(float duration)
    {
        _pendingStun = true;
        _pendingStunDuration = duration;
    }

    public void ResetChargeHitWall()
    {
        _chargeHitWall = false;
    }

    public bool HasPendingStun()
    {
        return _pendingStun;
    }

    public bool HasHitWall()
    {
        return _chargeHitWall;
    }

    public bool IsGrounded()
    {
        return _characterController.isGrounded;
    }

    public Transform PlayerTransform
    {
        get { return _playerTransform; }
    }

    public CharacterController CharacterController
    {
        get { return _characterController; }
    }

    public Vector3 ChargeDirection
    {
        get { return _chargeDirection; }
        set { _chargeDirection = value; }
    }

    public float CurrentChargeSpeed
    {
        get { return _currentChargeSpeed; }
        set { _currentChargeSpeed = value; }
    }

    public Vector3 VerticalVelocity
    {
        get { return _verticalVelocity; }
        set { _verticalVelocity = value; }
    }

    public float DiscoveryHopForce
    {
        get { return _discoveryHopForce; }
    }

    public float WindupRetreatSpeed
    {
        get { return _windupRetreatSpeed; }
    }

    public float ChargeSpeed
    {
        get { return _chargeSpeed; }
    }

    public float MovementSpeedMultiplier =>
        _elementStatus != null
            ? _elementStatus.MovementSpeedMultiplier
            : 1f;

}
