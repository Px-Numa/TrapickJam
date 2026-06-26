using System;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyController : MonoBehaviour
{
    private enum EnemyState
    {
        Idle,     // 待機：プレイヤーを検知するまで静止
        Hop,      // 発見ジャンプ：プレイヤーを見つけた瞬間にその場で跳ねる
        Windup,   // 溜め：プレイヤーの方を向きながら後退し突進の予備動作を行う
        Charge,   // 突進：突進開始時の方向に固定して直線高速移動する
        Rest,     // 休憩：突進後に徐々に減速して静止する
        Launched, // 外部からの力による飛翔状態（トラップ等に弾かれた際）
    }

    [SerializeField] private float _detectionRange = 10.0f;     // プレイヤーを検知する半径距離
    [SerializeField] private float _windupDuration = 0.7f;      // 溜め（後退）の継続時間（秒）
    [SerializeField] private float _windupRetreatSpeed = 1.7f;  // 溜め中の後退速度（プレイヤーと逆方向へ）
    [SerializeField] private float _chargeSpeed = 15.0f;        // 突進速度
    [SerializeField] private float _chargeDuration = 1.2f;      // 突進の最大持続時間
    [Min(0.01f)][SerializeField] private float _brakeDuration = 1.2f; // 突進後のブレーキ時間
    [SerializeField] private float _discoveryHopForce = 5.0f;   // プレイヤーを発見した瞬間のジャンプ力
    [SerializeField] private float _hopMinDuration = 0.2f;      // ジャンプ後に着地判定を始めるまでの最低待機時間
    [SerializeField] private float _turnSpeed = 10.0f;          // プレイヤー方向への回転速度
    [SerializeField] private Transform _visualRoot;              // 見た目のルートTransform（回転はこちらに適用する）
    [SerializeField] private int _maxHp = 1;                     // 最大HP
    [SerializeField] private ElementDefinition[] _weaknesses = {}; // 弱点属性リスト
    [SerializeField] private int _weaknessMultiplier = 2;          // 弱点属性のダメージ倍率
    [SerializeField] private float _rigidbodyPushPower = 2.0f;      // 接触した動かせるオブジェクト（デコイ等）を押し出す目標速度（体当たりは少し強め。Inspectorで微調整可）

    public float HpRatio => _maxHp > 0 ? Mathf.Clamp01((float)_currentHp / _maxHp) : 0f;
    public ComboTracker ComboTracker => _comboTracker;

    public event Action OnDamaged;
    public event Action OnDied;

    private int _currentHp;
    private EnemyState _currentState = EnemyState.Idle;
    private CharacterController _characterController;
    private Transform _playerTransform;
    private ComboTracker _comboTracker;
    private Vector3 _verticalVelocity;
    private float _stateTimer;
    private Vector3 _chargeDirection;   // 突進開始時に確定した進行方向（途中で変化しない）
    private float _currentChargeSpeed;  // 突進中の現在速度（ブレーキ時に0へ向けて減衰させる）
    private bool _chargeHitWall;        // 突進中に壁へ衝突したことを示すフラグ
    private IEnemyMovement _currentMovement; // Launched 状態で使用する移動処理オブジェクト

    private const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _comboTracker = GetComponent<ComboTracker>();
        _currentHp = _maxHp;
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

        if (GameplayLock.IsLocked)
        {
            ApplyGravityOnly();
            return;
        }

        UpdateState();
        ExecuteState();
    }

    private void UpdateGravity()
    {
        if (_characterController.isGrounded && _verticalVelocity.y < 0.0f)
        {
            _verticalVelocity.y = GroundedGravity;
        }
        _verticalVelocity.y += Gravity * Time.deltaTime;
    }

    // 毎フレーム呼ばれ、現在の状態に応じた遷移条件を評価して状態を切り替える。
    // _stateTimer はここで一括して減算する（各状態が「持続時間を使い切ったか」の判定に使う）。
    // プレイヤーへの参照がない場合は遷移を行わず早期リターンする。
    private void UpdateState()
    {
        _stateTimer -= Time.deltaTime;

        // 標的を解決する（検知範囲内にデコイがあればデコイ優先、無ければプレイヤー）。
        Transform target = GetCurrentTarget();
        if (target == null) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0.0f;
        float distanceToTarget = toTarget.magnitude;

        switch (_currentState)
        {
            case EnemyState.Idle:
                // 標的が検知範囲内に入ったら発見ジャンプへ遷移する。
                if (distanceToTarget <= _detectionRange)
                {
                    ChangeState(EnemyState.Hop);
                }
                break;

            case EnemyState.Hop:
                // _hopMinDuration が経過した後、かつ着地済みであれば溜めへ遷移する。
                // タイマーだけでなく isGrounded の両方を要求するのは、ジャンプ直後に
                // 「まだ地面から離れていないフレーム」で即座に遷移してしまうのを防ぐため。
                if (_stateTimer <= 0.0f && _characterController.isGrounded)
                {
                    ChangeState(EnemyState.Windup);
                }
                break;

            case EnemyState.Windup:
                // _windupDuration 経過後、突進を開始する。
                // BeginCharge 内で突進方向を確定してから Charge に遷移するため、
                // ChangeState ではなく BeginCharge を直接呼ぶ。
                if (_stateTimer <= 0.0f)
                {
                    BeginCharge();
                }
                break;

            case EnemyState.Charge:
                // 突進の最大持続時間を使い切るか、壁への衝突を検知したら休憩へ遷移する。
                // _chargeHitWall は OnControllerColliderHit で真になり、Rest 遷移時にリセットされる。
                if (_stateTimer <= 0.0f || _chargeHitWall)
                {
                    ChangeState(EnemyState.Rest);
                }
                break;

            case EnemyState.Rest:
                // _brakeDuration かけて減速が完了したら Idle に戻る。
                if (_stateTimer <= 0.0f)
                {
                    ChangeState(EnemyState.Idle);
                }
                break;

        }
    }

    private void ChangeState(EnemyState newState)
    {
        _currentState = newState;

        switch (newState)
        {
            case EnemyState.Hop:
                _verticalVelocity.y = _discoveryHopForce;
                _stateTimer = _hopMinDuration;
                break;

            case EnemyState.Windup:
                _stateTimer = _windupDuration;
                break;

            case EnemyState.Rest:
                _currentChargeSpeed = _chargeSpeed;
                _stateTimer = _brakeDuration;
                _chargeHitWall = false;
                break;

            case EnemyState.Charge:
                _currentChargeSpeed = _chargeSpeed;
                _stateTimer = _chargeDuration;
                _chargeHitWall = false;
                break;

            case EnemyState.Launched:
                // _currentMovement・_stateTimer は BeginExternalMovement 側で設定済みのためここでは変更しない
                _currentChargeSpeed = 0.0f;
                _chargeHitWall = false;
                break;

            case EnemyState.Idle:
                _currentChargeSpeed = 0.0f;
                _comboTracker?.ResetCombo();
                break;
        }
    }

    // 溜めが完了した瞬間のプレイヤー方向を突進方向として固定してから Charge へ遷移する。
    private void BeginCharge()
    {
        Transform target = GetCurrentTarget();

        if (target == null)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        Vector3 dir = target.position - transform.position;
        dir.y = 0.0f;

        if (dir.sqrMagnitude < 0.001f)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        _chargeDirection = dir.normalized;
        ChangeState(EnemyState.Charge);
    }

    private void ExecuteState()
    {
        switch (_currentState)
        {
            case EnemyState.Idle:
                ApplyGravityOnly();
                break;

            case EnemyState.Hop:
                DoHop();
                break;

            case EnemyState.Windup:
                DoWindup();
                break;

            case EnemyState.Charge:
                DoCharge();
                break;

            case EnemyState.Rest:
                DoRest();
                break;

            case EnemyState.Launched:
                DoLaunch();
                break;
        }
    }

    private void ApplyGravityOnly()
    {
        _characterController.Move(_verticalVelocity * Time.deltaTime);
    }

    // 発見ジャンプ処理。その場で跳ねながらプレイヤーの方を向く。
    private void DoHop()
    {
        Transform target = GetCurrentTarget();

        if (target != null)
        {
            Vector3 dirToTarget = target.position - transform.position;
            dirToTarget.y = 0.0f;
            if (dirToTarget.sqrMagnitude > 0.001f)
            {
                RotateVisualToward(dirToTarget.normalized);
            }
        }

        _characterController.Move(_verticalVelocity * Time.deltaTime);
    }

    // 溜め処理。プレイヤーの方を向きながらゆっくり後退する。
    private void DoWindup()
    {
        Transform target = GetCurrentTarget();
        if (target == null) { ApplyGravityOnly(); return; }

        Vector3 dirToTarget = target.position - transform.position;
        dirToTarget.y = 0.0f;
        if (dirToTarget.sqrMagnitude < 0.001f) { ApplyGravityOnly(); return; }

        dirToTarget.Normalize();
        RotateVisualToward(dirToTarget);

        Vector3 velocity = -dirToTarget * _windupRetreatSpeed + _verticalVelocity;
        _characterController.Move(velocity * Time.deltaTime);
    }

    // 突進処理。BeginCharge() で確定した固定方向へ直線移動する。
    private void DoCharge()
    {
        RotateVisualToward(_chargeDirection);
        Vector3 velocity = _chargeDirection * _currentChargeSpeed + _verticalVelocity;
        _characterController.Move(velocity * Time.deltaTime);
    }

    // 休憩処理。突進の速度を _brakeDuration かけて線形に0まで落とす。
    private void DoRest()
    {
        float progress = 1.0f - Mathf.Clamp01(_stateTimer / _brakeDuration);
        _currentChargeSpeed = Mathf.Lerp(_chargeSpeed, 0.0f, progress);

        Vector3 velocity = _chargeDirection * _currentChargeSpeed + _verticalVelocity;
        _characterController.Move(velocity * Time.deltaTime);
    }

    // 外部移動オブジェクト（IEnemyMovement）に移動処理を委譲する。
    // 移動完了かつ最低滞空時間（_stateTimer）経過後に Idle へ戻る。
    private void DoLaunch()
    {
        if (_currentMovement == null)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        bool done = _currentMovement.UpdateMovement(
            _characterController,
            ref _verticalVelocity,
            _characterController.isGrounded,
            Time.deltaTime
        );

        // _stateTimer は UpdateState の先頭で減算済みのため、ここでは残量のみ確認する
        if (done && _stateTimer <= 0f)
        {
            ChangeState(EnemyState.Idle);
        }
    }

    public void TakeDamage(int amount, ElementDefinition element = null)
    {
        int finalDamage = IsWeakTo(element) ? amount * _weaknessMultiplier : amount;
        _currentHp -= finalDamage;
        OnDamaged?.Invoke();
        if (_currentHp <= 0)
        {
            Die();
        }
    }

    private bool IsWeakTo(ElementDefinition element)
    {
        if (element == null) return false;
        foreach (ElementDefinition w in _weaknesses) if (w == element) return true;
        return false;
    }

    private void Die()
    {
        OnDied?.Invoke();
        Destroy(gameObject);
    }

    // 各トラップから呼ばれる。IEnemyMovement に従って Launched 状態へ遷移する。
    // 新しいトラップを追加するときはこのメソッドを呼ぶだけでよく、
    // EnemyController 側のコードを変更する必要はない。
    // minAirTime: 離地直後に isGrounded を誤検知しないための最低滞空時間（秒）
    public void BeginExternalMovement(IEnemyMovement movement, float minAirTime = 0f)
    {
        _currentMovement = movement;
        // OnBegin で垂直速度など移動開始時の初期化を行う
        _currentMovement.OnBegin(ref _verticalVelocity);
        ChangeState(EnemyState.Launched);
        // ChangeState 内の初期化を上書きして最低滞空時間を設定する
        _stateTimer = minAirTime;
    }

    // 現在の標的を返す。検知範囲内に生存デコイがあればそれを優先し、無ければプレイヤーを返す。
    // これにより「デコイで敵を引き付ける」誘導を、各行動（検知・溜め・突進）へ最小差分で反映する。
    private Transform GetCurrentTarget()
    {
        DecoyController decoy = DecoyController.GetNearestActive(transform.position, _detectionRange);

        if (decoy != null)
        {
            return decoy.transform;
        }

        return _playerTransform;
    }

    private void RotateVisualToward(Vector3 direction)
    {
        Transform target = _visualRoot != null ? _visualRoot : transform;
        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        target.rotation = Quaternion.Slerp(
            target.rotation,
            targetRotation,
            _turnSpeed * Time.deltaTime
        );
    }

    // 突進中に壁（床・天井以外）に衝突したことを検知する。
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // 接触した動かせるオブジェクト（デコイ等）を押し出す。突進かどうかに関わらず、ぶつかれば押す。
        RigidbodyPushUtil.Push(hit, _rigidbodyPushPower);

        if (_currentState != EnemyState.Charge) return;

        // 床・天井（法線がほぼ上下）は無視し、壁状の衝突のみを対象とする。
        if (Mathf.Abs(hit.normal.y) >= 0.5f) return;

        // 同一の突進中に複数回ヒット処理が走ってデコイHPが一気に削れるのを防ぐため、
        // この突進で最初の壁状衝突のときだけ処理する（_chargeHitWall は Rest 遷移時にリセットされる）。
        if (_chargeHitWall) return;
        _chargeHitWall = true;

        // 当たった相手がダメージを受けられる（デコイ等）なら、突進ヒットを通知する。
        // 通常の壁では取得できず null になり、何も起きない（従来どおり Rest へ遷移するだけ）。
        IChargeDamageable damageable = hit.collider.GetComponentInParent<IChargeDamageable>();
        damageable?.OnChargeHit();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _detectionRange);
    }
}
