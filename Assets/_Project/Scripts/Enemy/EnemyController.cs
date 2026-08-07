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
    public int CurrentHp => _currentHp;
    public bool IsDead => _isDead;

    // HP が 0 になったあとの死亡猶予（赤点滅）中かどうか。
    // この間も IsDead は false のままにしてある。トラップの発動判定・属性付与・拘束などが
    // IsDead で対象を弾いているため、false を保つことで「コンボが続く限り殴り続けられる」状態になる。
    public bool IsDying => _isDying;

    // 死亡猶予中にトラップで与えた最終ダメージの合計。死亡時のオーバーキルボーナスの原資になる。
    public int OverkillDamage => _overkillDamage;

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
    // 死亡猶予（赤点滅）に入った瞬間に発火する。EnemyVFX が赤点滅の開始に使う。
    public event Action OnDeathGraceBegan;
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
    public DyingState DyingState { get; private set; }
    public EnemyPatrol Patrol { get; private set; }

    /// <summary>
    /// 各状態が「やることを終えて待機に戻る」ときの遷移先。
    /// 死亡猶予中の敵が吹っ飛ばしや拘束から復帰したときに、通常の待機（＝索敵・追跡の再開）へ
    /// 戻ってしまわないよう、猶予中は <see cref="DyingState"/> を返す。
    /// </summary>
    public IEnemyState NeutralState => _isDying ? (IEnemyState)DyingState : IdleState;

    private int _currentHp;
    protected CharacterController _characterController;
    protected Transform _playerTransform;
    private ComboTracker _comboTracker;
    private EnemyElementStatus _elementStatus;
    private IEnemyDamageGate _damageGate;
    private IEnemyDamageModifier _damageModifier;
    private bool _combatEnabled = true;
    private bool _isInitializingHealth;

    /// <summary>HP再設定中か。UI更新は許可しつつ、被弾VFXだけを抑止するために使う。</summary>
    public bool IsInitializingHealth => _isInitializingHealth;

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
    // 外部移動で発生した落下だけを追跡する。通常の索敵ジャンプやボス固有ジャンプは対象外。
    private bool _isFallDamageArmed;
    private bool _hasLeftGroundForFallDamage;
    private bool _fallDamageFromTrap;
    private float _fallPeakFeetY;
    private DecoyController _trackedDecoy;
    private DecoyController _evaluatedDecoy;
    private float _lastDecoyVisibleTime = float.NegativeInfinity;
    private int _decoyEvaluationFrame = -1;

    private bool _isDead;
    // 死亡猶予（赤点滅）の状態。詳細は IsDying / OverkillDamage のコメントを参照。
    private bool _isDying;
    private float _deathGraceTimer;
    private int _overkillDamage;
    private bool _suppressNextDamageFeedback;
    // 吹っ飛び中の敵に掛かる重力加速度（m/s²）。
    // 吹っ飛び予告線（LaunchMovement.PredictHorizontalDistance）が放物運動の射程計算に参照するため、
    // 重力定数の単一情報源としてここで public 公開する（マジックナンバーの二重定義を避ける）。
    public const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;
    private const float MinimumFallDamageHeight = 3f;
    // 現在のスプリング（初速20・角度80度）が平地から到達する最高点を基準にする。
    private const float FallDamageReferenceHeight = 9.7f;
    private const int FallDamageAtReferenceHeight = 50;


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

        DyingState = new DyingState(this);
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
        RespawnSession.RegisterEnemy(
            gameObject.scene.name,
            CheckpointObjectKey.For(transform));

        _characterController =
    GetComponent<CharacterController>();

        _comboTracker =
            GetComponent<ComboTracker>();

        _damageGate =
            GetComponent<IEnemyDamageGate>();

        _damageModifier =
            GetComponent<IEnemyDamageModifier>();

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
        CancelPendingFallDamage();
        _maxHp = Mathf.Max(1, maxHp);
        _currentHp = _maxHp;
        _isDead = false;
        _isDying = false;
        _deathGraceTimer = 0f;
        _overkillDamage = 0;
        _isInitializingHealth = true;
        try
        {
            OnDamaged?.Invoke();
        }
        finally
        {
            _isInitializingHealth = false;
        }
    }

    public void RestoreCheckpointState(
        int health,
        Vector3 position,
        Quaternion rotation,
        ElementDefinition element,
        float elementRemainingDuration)
    {
        CancelPendingFallDamage();
        _isDead = false;
        _isDying = false;
        _deathGraceTimer = 0f;
        _overkillDamage = 0;
        _combatEnabled = true;
        _currentHp = Mathf.Clamp(health, 1, _maxHp);

        WarpTo(position);
        transform.rotation = rotation;

        if (StateMachine != null && IdleState != null)
        {
            StateMachine.ChangeState(IdleState);
        }

        _elementStatus?.RestoreCheckpointStatus(
            element,
            elementRemainingDuration);

        _isInitializingHealth = true;
        try
        {
            OnDamaged?.Invoke();
        }
        finally
        {
            _isInitializingHealth = false;
        }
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

        // インベントリ表示中などゲームプレイがロックされている間は、思考・行動を停止して重力のみ適用する。
        // 死亡猶予のカウントダウンもこの下に置き、プレイヤーが操作できない間は進まないようにする。
        if (GameplayLock.IsLocked)
        {
            ApplyGravityOnly();
            return;
        }

        // Time.deltaTime を使うため、ポーズ中（Time.timeScale = 0）は自動的に止まる。
        //
        // 戦闘無効（_combatEnabled）の判定より前に置く。あちらは「まだ戦闘に参加していない」を
        // 表すフラグで、プレイヤーの操作可否とは無関係。後ろに置くと、HP0 の敵が戦闘無効にされた
        // 瞬間に猶予が止まり、赤点滅のまま永久に固まってコンボ表示も出っぱなしになる。
        if (_isDying)
        {
            _deathGraceTimer -= Time.deltaTime;

            if (_deathGraceTimer <= 0f)
            {
                Die();
                return;
            }
        }

        if (!_combatEnabled)
        {
            ApplyGravityOnly();
            return;
        }

        StateMachine.Tick();
    }

    private void LateUpdate()
    {
        ResolveFallDamageLanding();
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

            if (_damageGate.ApplyElementOnBlockedDamage)
            {
                _elementStatus?.ApplyStatusWithoutReaction(
                    element
                );
            }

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

        int elementalDamageAmount = amount;

        if (!ignoreDamageGate &&
            _damageModifier != null)
        {
            amount = _damageModifier.ModifyBaseDamage(
                amount,
                element,
                combo,
                fromTrap,
                elementalContext
            );

            if (amount <= 0)
            {
                return false;
            }
        }

        // 死亡猶予（赤点滅）中は HP を削るものが無いため、通常の被弾処理とは別経路で扱う。
        if (_isDying)
        {
            return TakeOverkillDamage(
                amount,
                elementalDamageAmount,
                element,
                combo,
                fromTrap,
                elementalContext
            );
        }

        int finalDamage = CalculateFinalDamage(amount, element, combo);

        _currentHp -= finalDamage;


        OnDamaged?.Invoke();

        // 属性攻撃の処理は死亡判定より前に行う。
        // これにより、致死ダメージで敵を倒しきった場合でも属性反応（スコア加算・効果音）が発動する。
        // また「HP0でも即死せず一定時間点滅してから消滅」する死亡猶予でも、
        // 猶予の開始時点で属性状態が付与済みになる（点滅中に属性状態を反映できる）。
        // 反応の固定ダメージ／DoT は element を渡さずに TakeDamage を呼ぶため、ここへ再入して二重発火することはない。
        // Die() は _isDead ガード付きのため、反応のバーストが先に倒しても二重死亡にはならない。
        ApplyElementalHit(
            elementalDamageAmount,
            element,
            combo,
            fromTrap,
            elementalContext
        );

        if (_currentHp <= 0)
        {
            // トラップ由来の致死打だけが死亡猶予に入る。
            // スパイクや炎上 DoT による致死は従来どおり即死させ、オーバーキルの対象外とする。
            if (fromTrap)
            {
                BeginDeathGrace();
            }
            else
            {
                Die();
            }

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

    // 死亡猶予中の被弾処理。猶予をリセットし、与えたダメージを超過ダメージとして蓄積する。
    // トラップ以外（スパイク、炎上 DoT、感電の追撃）は猶予も超過量も動かさず、演出も出さずに捨てる。
    // HP は既に 0 で削るものが無く、そこに被弾演出だけを出すとリセットできたように見えてしまうため。
    //
    // 戻り値は TakeDamage と同じ「ダメージが通ったか」。トラップ被弾なら true を返すため、
    // 猶予中でもトラップ側の被弾 SE・VFX（SpringTrap などが戻り値で出し分けている）が鳴る。
    private bool TakeOverkillDamage(
        int amount,
        int elementalDamageAmount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        if (!fromTrap)
        {
            return false;
        }

        // 超過量はコンボ倍率・弱点倍率を掛けた後の最終ダメージで数える。
        // 高コンボほどオーバーキルボーナスが伸びる。
        _overkillDamage += CalculateFinalDamage(amount, element, combo);
        _deathGraceTimer = OverkillSettings.Resolve().DeathGraceDuration;

        OnDamaged?.Invoke();
        ApplyElementalHit(
            elementalDamageAmount,
            element,
            combo,
            fromTrap,
            elementalContext
        );
        Behaviour?.PlayHitAnimation();
        OnTrapDamaged?.Invoke();

        return true;
    }

    // コンボ倍率と弱点倍率を掛けた最終ダメージを返す。両者は掛け算で重なる
    // （例：3コンボ×弱点2倍 = 1.7×2 = 3.4倍）。
    // 端数は四捨五入。倍率はいずれも1以上のため、戻り値は元の amount を下回らない。
    private int CalculateFinalDamage(int amount, ElementDefinition element, int combo)
    {
        float comboMultiplier = GetComboMultiplier(combo);
        float weaknessMultiplier = IsWeakTo(element) ? _weaknessMultiplier : 1f;

        return Mathf.RoundToInt(amount * comboMultiplier * weaknessMultiplier);
    }

    private void ApplyElementalHit(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext)
    {
        if (element == null)
        {
            return;
        }

        elementalContext ??= new ElementalHitContext(
            amount,
            combo,
            fromTrap,
            element);

        _elementStatus?.ApplyElementalHit(
            element,
            elementalContext);
    }

    // 死亡猶予（赤点滅）を開始する。
    // HP を 0 に切り上げて HP バーを空表示にし、行動を止め、コンボのリセットを保留する。
    private void BeginDeathGrace()
    {
        if (_isDying || _isDead)
        {
            return;
        }

        _isDying = true;
        _currentHp = 0;
        // 超過ダメージは「赤点滅に入ってからの被弾」だけを数えるため、致死打の超過分はここで捨てる。
        _overkillDamage = 0;
        _deathGraceTimer = OverkillSettings.Resolve().DeathGraceDuration;

        // 猶予のカウントダウンは Update() で進むため、このコンポーネントが無効なままだと
        // 敵が猶予状態のまま永久に死ななくなる。
        // チュートリアルは演出のために EnemyController を止めることがある
        // （TutorialEnemyPathDriver.Initialize、TutorialController のガイドスライム）ので、
        // そこへ致死トラップが当たっても必ず死にきれるよう、ここで有効化する。
        enabled = true;

        _comboTracker?.HoldReset(true);

        // 吹っ飛ばし系トラップの多くは BeginExternalMovement を呼んでから TakeDamage を呼ぶ
        // （SpringTrap / BombTrap / MagicPunchTrap / ArrowTrap / CrossbowTrap / DynamiteTrap / SpikeController）。
        // ここで無条件に DyingState へ移すと、始まったばかりの吹っ飛びを打ち消してしまい、
        // 敵がその場に留まって次のトラップまで届かなくなる（＝コンボが繋がらない）。
        // 吹っ飛び中・拘束中はその状態を最後まで走らせ、終了時に NeutralState 経由で DyingState へ戻す。
        bool isExternallyDriven =
            StateMachine.CurrentState == LaunchedState ||
            StateMachine.CurrentState == StunnedState;

        if (!isExternallyDriven)
        {
            StateMachine.ChangeState(DyingState);
        }

        OnDeathGraceBegan?.Invoke();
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
        _isDying = false;

        // OnAnyEnemyDied の購読側（GameplayResultTracker）が、維持したままのコンボ数と
        // OverkillDamage を読む。そのためコンボの終了処理はこのイベントより後に行う。
        OnAnyEnemyDied?.Invoke(this);
        OnDied?.Invoke();

        // 猶予の間ずっと保留していたコンボを、死亡と同じフレームで終了させる。
        // これにより COMBO BONUS と DEFEAT が従来どおり1枚のメッセージにまとまる。
        _comboTracker?.ReleaseHoldAndReset();

        Destroy(gameObject);
    }

    // 敵を指定ワールド座標へ瞬間移動させる（トラップ被弾時にトラップ中央へ揃える用途）。
    // CharacterController が有効なまま transform.position を書き換えると、
    // 内部キャッシュ位置との食い違いで次の Move 時に位置が巻き戻るため、一時的に無効化してから移動する。
    // （同パターンの既存実装: TutorialController.TeleportPlayer）
    public void WarpTo(Vector3 destination)
    {
        // トラップ中央への引き寄せ・チュートリアルのテレポートを落下として数えない。
        // この直後に再発射する罠は BeginExternalMovement で新しい落下計測を開始する。
        CancelPendingFallDamage();

        _characterController.enabled = false;
        transform.position = destination;
        _characterController.enabled = true;

        // Project Settings の AutoSyncTransforms が無効（DynamicsManager.m_AutoSyncTransforms: 0）のため、
        // 直後の物理処理（吹っ飛び移動や物理クエリ）が古い位置を参照しないよう明示的に同期する
        Physics.SyncTransforms();
    }

    public void BeginExternalMovement(
        IEnemyMovement movement,
        float minAirTime = 0f,
        bool fallDamageFromTrap = true)
    {
        _currentMovement = movement;

        // 飛行中に別の吹っ飛ばしを受けた場合、直前の落下は新しい罠が受け止めた扱いにする。
        // そのため現在位置から新しい飛行として最高点を測り直す。
        ArmFallDamage(fallDamageFromTrap);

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

    private void ArmFallDamage(bool fromTrap)
    {
        _isFallDamageArmed = true;
        _hasLeftGroundForFallDamage = false;
        _fallDamageFromTrap = fromTrap;
        _fallPeakFeetY = GetFeetY();
    }

    private void ResolveFallDamageLanding()
    {
        if (!_isFallDamageArmed ||
            _characterController == null ||
            !_characterController.enabled ||
            _isDead)
        {
            return;
        }

        float feetY = GetFeetY();
        _fallPeakFeetY = Mathf.Max(_fallPeakFeetY, feetY);

        // 発射フレームは CharacterController.isGrounded が発射前の値を返すことがある。
        // 上向き速度も離地扱いにすることで、そのフレームに誤って着地判定しない。
        if (!_hasLeftGroundForFallDamage)
        {
            if (!_characterController.isGrounded || _verticalVelocity.y > 0f)
            {
                _hasLeftGroundForFallDamage = true;
            }
            else if (StateMachine == null || StateMachine.CurrentState != LaunchedState)
            {
                // 水平移動だけで離地せずに Launched が終了した場合は、後のジャンプへ持ち越さない。
                CancelPendingFallDamage();
            }

            return;
        }

        if (!_characterController.isGrounded || _verticalVelocity.y > 0f)
        {
            return;
        }

        float fallHeight = Mathf.Max(0f, _fallPeakFeetY - feetY);
        bool fromTrap = _fallDamageFromTrap;
        CancelPendingFallDamage();

        int damage = CalculateFallDamage(fallHeight);
        if (damage <= 0)
        {
            return;
        }

        int combo = _comboTracker != null ? _comboTracker.CurrentCombo : 0;
        TakeDamage(damage, null, combo, fromTrap);
    }

    private int CalculateFallDamage(float fallHeight)
    {
        if (fallHeight <= MinimumFallDamageHeight)
        {
            return 0;
        }

        float referenceDamageHeight = Mathf.Max(
            0.01f,
            FallDamageReferenceHeight - MinimumFallDamageHeight
        );
        float damagingHeight = fallHeight - MinimumFallDamageHeight;
        float scaledDamage =
            FallDamageAtReferenceHeight * damagingHeight / referenceDamageHeight;

        return Mathf.Max(1, Mathf.RoundToInt(scaledDamage));
    }

    private float GetFeetY()
    {
        return _characterController.bounds.min.y;
    }

    private void CancelPendingFallDamage()
    {
        _isFallDamageArmed = false;
        _hasLeftGroundForFallDamage = false;
        _fallDamageFromTrap = false;
        _fallPeakFeetY = 0f;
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
        CancelPendingFallDamage();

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
