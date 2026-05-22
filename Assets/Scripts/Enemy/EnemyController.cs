using System;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyController : MonoBehaviour
{
    private enum EnemyState
    {
        Idle,    // 待機：プレイヤーを検知するまで静止
        Hop,     // 発見ジャンプ：プレイヤーを見つけた瞬間にその場で跳ねる
        Windup,  // 溜め：プレイヤーの方を向きながら後退し突進の予備動作を行う
        Charge,  // 突進：突進開始時の方向に固定して直線高速移動する
        Rest,      // 休憩：突進後に徐々に減速して静止する
        Knockback, // 吹っ飛び：トラップに弾かれた際の強制移動状態
    }

    [SerializeField] private float _detectionRange = 10.0f;      // プレイヤーを検知する半径距離
    [SerializeField] private float _windupDuration = 0.7f;       // 溜め（後退）の継続時間（秒）
    [SerializeField] private float _windupRetreatSpeed = 1.7f;   // 溜め中の後退速度（プレイヤーと逆方向へ）
    [SerializeField] private float _chargeSpeed = 15.0f;         // 突進速度
    [SerializeField] private float _chargeDuration = 1.2f;       // 突進の最大持続時間
    [Min(0.01f)][SerializeField] private float _brakeDuration = 1.2f;  // 突進後のブレーキ時間
    [SerializeField] private float _discoveryHopForce = 5.0f;    // プレイヤーを発見した瞬間のジャンプ力
    [SerializeField] private float _hopMinDuration = 0.2f;       // ジャンプ後に着地判定を始めるまでの最低待機時間
    [SerializeField] private float _turnSpeed = 10.0f;           // プレイヤー方向への回転速度
    [SerializeField] private Transform _visualRoot;               // 見た目のルートTransform（回転はこちらに適用する）
    [SerializeField] private float _knockbackDeceleration = 18.0f; // 吹っ飛び時の水平減速度
    [SerializeField] private float _knockbackUpForce = 4.0f;       // 吹っ飛び開始時に加える上方向の初速
    [SerializeField] private int _maxHp = 1;                        // 最大HP
    [SerializeField] private ElementDefinition[] _weaknesses = {}; // 弱点属性リスト

    public float HpRatio => _maxHp > 0 ? Mathf.Clamp01((float)_currentHp / _maxHp) : 0f;

    public event Action OnDamaged;
    public event Action OnDied;

    private int _currentHp;
    private EnemyState _currentState = EnemyState.Idle;
    private CharacterController _characterController;
    private Transform _playerTransform;
    private ComboTracker _comboTracker;
    private Vector3 _verticalVelocity;
    private float _stateTimer;
    private Vector3 _chargeDirection;    // 突進開始時に確定した進行方向（途中で変化しない）
    private float _currentChargeSpeed;  // 突進中の現在速度（ブレーキ時に0へ向けて減衰させる）
    private bool _chargeHitWall;        // 突進中に壁へ衝突したことを示すフラグ
    private Vector3 _knockbackVelocity; // 吹っ飛び中の水平速度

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

        if (_playerTransform == null) return;

        Vector3 toPlayer = _playerTransform.position - transform.position;
        toPlayer.y = 0.0f;
        float distanceToPlayer = toPlayer.magnitude;

        switch (_currentState)
        {
            case EnemyState.Idle:
                // プレイヤーが検知範囲内に入ったら発見ジャンプへ遷移する。
                // 範囲外にいる間はこの状態に留まり続ける。
                if (distanceToPlayer <= _detectionRange)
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
                // 遷移先は ChangeState ではなく BeginCharge を直接呼ぶ。
                // BeginCharge 内で突進方向を確定してから状態を Charge に変えるため、
                // 方向確定と状態遷移を一か所にまとめている。
                if (_stateTimer <= 0.0f)
                {
                    BeginCharge();
                }
                break;

            case EnemyState.Charge:
                // 突進の最大持続時間（_chargeDuration）を使い切るか、
                // 壁への衝突（_chargeHitWall）を検知したら休憩へ遷移して減速を開始する。
                // _chargeHitWall は OnControllerColliderHit で真になり、Rest 遷移時にリセットされる。
                if (_stateTimer <= 0.0f || _chargeHitWall)
                {
                    ChangeState(EnemyState.Rest);
                }
                break;

            case EnemyState.Rest:
                // _brakeDuration かけて減速が完了したら Idle に戻り、次の検知を待つ。
                if (_stateTimer <= 0.0f)
                {
                    ChangeState(EnemyState.Idle);
                }
                break;

            case EnemyState.Knockback:
                // 水平速度がほぼゼロになったらIdleへ戻る
                if (_knockbackVelocity.sqrMagnitude < 0.01f)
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
                _stateTimer = _hopMinDuration;  // 着地判定の最低待機時間として使う
                break;

            case EnemyState.Windup:
                _stateTimer = _windupDuration;
                break;

            case EnemyState.Rest:
                _currentChargeSpeed = _chargeSpeed;  // ブレーキ開始時の速度を突進速度から引き継ぐ
                _stateTimer = _brakeDuration;
                _chargeHitWall = false;
                break;

            case EnemyState.Charge:
                _currentChargeSpeed = _chargeSpeed;
                _stateTimer = _chargeDuration;
                _chargeHitWall = false;
                break;

            case EnemyState.Knockback:
                _currentChargeSpeed = 0.0f;
                _chargeHitWall = false;
                break;

            case EnemyState.Idle:
                _currentChargeSpeed = 0.0f;
                _comboTracker?.ResetCombo();  // Idleに戻ったらコンボリセット
                break;
        }
    }

    // 溜めが完了した瞬間のプレイヤー方向を突進方向として固定してからChargeへ遷移する。
    private void BeginCharge()
    {
        Vector3 dir = _playerTransform.position - transform.position;
        dir.y = 0.0f;

        if (dir.sqrMagnitude < 0.001f)  // プレイヤーとほぼ同位置なら突進しない
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        _chargeDirection = dir.normalized;  // 方向確定はChangeState前に行う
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

            case EnemyState.Knockback:
                DoKnockback();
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
        if (_playerTransform != null)
        {
            Vector3 dirToPlayer = _playerTransform.position - transform.position;
            dirToPlayer.y = 0.0f;
            if (dirToPlayer.sqrMagnitude > 0.001f)
            {
                RotateVisualToward(dirToPlayer.normalized);
            }
        }

        _characterController.Move(_verticalVelocity * Time.deltaTime);
    }

    // 溜め処理。プレイヤーの方を向きながらゆっくり後退する。
    private void DoWindup()
    {
        if (_playerTransform == null) { ApplyGravityOnly(); return; }

        Vector3 dirToPlayer = _playerTransform.position - transform.position;
        dirToPlayer.y = 0.0f;
        if (dirToPlayer.sqrMagnitude < 0.001f) { ApplyGravityOnly(); return; }

        dirToPlayer.Normalize();
        RotateVisualToward(dirToPlayer);

        Vector3 velocity = -dirToPlayer * _windupRetreatSpeed + _verticalVelocity;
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

    [SerializeField] private int _weaknessMultiplier = 2;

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
        foreach (var w in _weaknesses) if (w == element) return true;
        return false;
    }

    private void Die()
    {
        OnDied?.Invoke();
        Destroy(gameObject);
    }

    // ArrowTrapから呼ばれる。指定方向・力で吹っ飛ばし、Knockback状態に強制遷移する。
    public void ApplyKnockback(Vector3 direction, float force)
    {
        _knockbackVelocity = direction * force;
        _verticalVelocity.y = _knockbackUpForce;
        ChangeState(EnemyState.Knockback);
    }

    // 吹っ飛び処理。水平速度を減速しながら移動し、速度が十分落ちたらIdleへ戻る。
    private void DoKnockback()
    {
        _knockbackVelocity = Vector3.MoveTowards(
            _knockbackVelocity,
            Vector3.zero,
            _knockbackDeceleration * Time.deltaTime
        );

        Vector3 velocity = _knockbackVelocity + _verticalVelocity;
        _characterController.Move(velocity * Time.deltaTime);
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
        if (_currentState != EnemyState.Charge) return;

        if (Mathf.Abs(hit.normal.y) < 0.5f)  // 法線のY成分が小さければ水平方向の衝突（壁）と判断
        {
            _chargeHitWall = true;
        }
    }

    // CharacterController のトリガーイベントは CC 側スクリプトで受け取る必要がある
    private void OnTriggerEnter(Collider other)
    {
        ITrapBehavior trap = other.GetComponentInParent<ITrapBehavior>();
        if (trap == null) return;

        trap.Activate(this, _comboTracker);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _detectionRange);
    }
}
