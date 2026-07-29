using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 5.0f;
    [SerializeField] private Transform _visualRoot;
    // 接触した動かせるオブジェクト（デコイ等）を押し出す目標速度。
    // 小さめにして「重い物をジワジワ押す」感触にする（Inspectorで微調整可）。
    [SerializeField] private float _rigidbodyPushPower = 1.2f;

    // タップとみなす最大入力時間（秒）。これ未満で離すと向きだけ変わり座標は移動しない。
    [Min(0f)] [SerializeField] private float _tapTurnThreshold = 0.12f;
    // この角度以上、現在の向きと入力方向が違えば「向き転換（タメ対象）」とみなす（度）。
    // これ未満（正面～近い向き）は即移動。値を小さくするほど小さな向き変更でもタメる。
    [Range(0f, 180f)] [SerializeField] private float _turnOnlyAngleThreshold = 45.0f;
    // 振り向きの角速度（度/秒）。瞬時ではなく「すごく素早く」振り向くための補間速度。
    // 大きいほど速い。例: 720 なら 90° を約 0.125 秒で回る。
    // ※旧 _turnSpeed（Slerp係数, 既存シーンに小さい値が保存済み）とは意味が異なるため、
    //   名前を変えて旧保存値と切り離し、全シーンでこの既定値が使われるようにしている。
    [Min(0f)] [SerializeField] private float _turnSpeedDegPerSec = 720.0f;

    // 追加：メグ(white)についているAnimatorを入れる
    [SerializeField] private Animator _animator;

    private CharacterController _characterController;
    private Vector3 _verticalVelocity;

    // 前フレームに移動入力があったか（入力開始フレームの検出用）。
    private bool _hadInputLastFrame;
    // 現在の連続入力で「移動」に移行済みか（タメを抜けたか）。
    private bool _isMoveCommitted;
    // 向き直り中の入力継続時間（タメ計測用、秒）。
    private float _turnHoldTimer;
    private Vector3 _knockbackDirection;
    private float _knockbackSpeed;
    private float _knockbackDeceleration;
    private float _knockbackRemainingTime;

    private const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;

    // 移動入力が「あり」と見なす最小の大きさ（二乗値）。微小なノイズ入力で向きが変わるのを防ぐ。
    private const float MoveInputThresholdSqr = 0.001f;

    // これ以下の残り角度なら「振り向き完了」とみなす（度）。旋回中アニメの判定に使う。
    private const float TurnAlignedEpsilonDeg = 1.0f;

    // 追加：Animator ControllerのParameter名「IsMoving」に対応
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    public Vector3 MoveDirection { get; private set; }
    public Vector3 LastMoveDirection { get; private set; } = Vector3.forward;

    public void ForceIdle()
    {
        MoveDirection = Vector3.zero;
        ResetInputState();

        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, false);
        }
    }

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();

        // シーンに配置されたビジュアルの初期の向きを、振り向き目標（LastMoveDirection）の初期値にする。
        // 既定値 Vector3.forward のままだと、シーンでキャラを +Z 以外に向けて配置していた場合、
        // 起動直後のアイドル処理がワールド +Z へ勝手に振り向いてしまうため、実際の向きに合わせる。
        if (_visualRoot != null)
        {
            Vector3 initialForward = _visualRoot.forward;
            initialForward.y = 0f;

            // 真上/真下向きなど水平成分が実質ゼロの場合は既定の forward を維持する（0除算・ゼロ正規化回避）。
            if (initialForward.sqrMagnitude > MoveInputThresholdSqr)
            {
                LastMoveDirection = initialForward.normalized;
            }
        }
    }

    private void Update()
    {
        if (_knockbackRemainingTime > 0f)
        {
            DoKnockbackMovement();
            return;
        }

        if (GameplayLock.IsLocked)
        {
            MoveDirection = Vector3.zero;
            Move(Vector3.zero);

            // 追加：操作不能中は移動アニメーションにしない
            if (_animator != null)
            {
                _animator.SetBool(IsMovingHash, false);
            }

            // 入力状態もリセットし、ロック解除直後にタメが誤発動しないようにする。
            ResetInputState();
            return;
        }

        Vector3 inputDirection = GetMoveDirection();
        bool hasInput = inputDirection.sqrMagnitude > MoveInputThresholdSqr;
        bool isStrafing = IsStrafePressed();

        // --- 入力なし：アイドルへリセット（向きは維持したまま停止）---
        if (!hasInput)
        {
            ResetInputState();
            MoveDirection = Vector3.zero;
            Move(Vector3.zero);              // 重力のみ適用
            // 入力を離した後も、直前に向き直り始めた方向（LastMoveDirection）へ
            // 回転を継続させ、タップ時の振り向きを最後まで完了させる。
            bool idleTurning = RotateVisualToward(LastMoveDirection);
            if (_animator != null)
            {
                // 旋回が終わるまでは歩行モーションを流し、棒立ち回転を防ぐ。向き切ったら Idle。
                _animator.SetBool(IsMovingHash, idleTurning);
            }
            return;
        }

        Vector3 inputDirectionN = inputDirection.normalized;

        // --- ストレイフ（Shift）：タメ・向き直り判定の対象外。従来通り通常移動 ---
        if (isStrafing)
        {
            // 「移動中コミット済み」に保ち、Shift 解除直後に静止扱いのタメが誤発動しないようにする。
            _isMoveCommitted = true;
            _turnHoldTimer = 0f;
            _hadInputLastFrame = true;

            // 向きは固定済みの LastMoveDirection（＝設置方向）へ素早く回転。
            // LastMoveDirection はここでは更新しないため「設置方向を維持したまま移動」を実現する。
            RotateVisualToward(LastMoveDirection);

            MoveDirection = inputDirection;
            Move(inputDirection);
            if (_animator != null)
            {
                _animator.SetBool(IsMovingHash, true);
            }
            return;
        }

        // --- 入力開始フレーム：即移動 or タメ を分類する ---
        if (!_hadInputLastFrame)
        {
            float angle = Vector3.Angle(LastMoveDirection, inputDirectionN);
            // 正面～近い向き＝即移動、それ以外（大きな向き転換）＝タメ（静止からの入力のみ発動）。
            _isMoveCommitted = angle <= _turnOnlyAngleThreshold;
            _turnHoldTimer = 0f;
        }
        _hadInputLastFrame = true;

        // 入力方向へ素早く（補間で）向く。設置方向 LastMoveDirection も追従させる。
        LastMoveDirection = inputDirectionN;
        bool stillTurning = RotateVisualToward(inputDirectionN);

        // タメ中なら入力継続時間を計測し、しきい値を超えたら移動へ移行する。
        if (!_isMoveCommitted)
        {
            _turnHoldTimer += Time.deltaTime;
            if (_turnHoldTimer >= _tapTurnThreshold)
            {
                _isMoveCommitted = true;
            }
        }

        if (_isMoveCommitted)
        {
            // 移動中：水平移動を行う。
            MoveDirection = inputDirection;
            Move(inputDirection);
            if (_animator != null)
            {
                _animator.SetBool(IsMovingHash, true);
            }
        }
        else
        {
            // タメ中：向きだけ変え、座標は動かさない（Move(zero) で重力のみ適用）。
            MoveDirection = Vector3.zero;
            Move(Vector3.zero);
            if (_animator != null)
            {
                // 旋回中は歩行モーションを流し、棒立ち回転を防ぐ。向き切ったら Idle。
                _animator.SetBool(IsMovingHash, stillTurning);
            }
        }
    }

    public void SetFacingDirection(Vector3 direction)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude <= MoveInputThresholdSqr)
        {
            return;
        }

        LastMoveDirection = direction.normalized;

        if (_visualRoot != null)
        {
            _visualRoot.rotation = Quaternion.LookRotation(
                LastMoveDirection,
                Vector3.up);
        }
    }

    /// <summary>
    /// CharacterControllerの衝突判定を保ったまま、指定方向へ減速しながら押し出す。
    /// 被弾中の操作ロックより優先し、衝撃波を受けた直後にも移動が止まらないようにする。
    /// </summary>
    public void ApplyKnockback(
        Vector3 direction,
        float distance,
        float duration)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude <=
                MoveInputThresholdSqr ||
            distance <= 0f ||
            duration <= 0f)
        {
            return;
        }

        _knockbackDirection = direction.normalized;
        _knockbackRemainingTime = duration;
        _knockbackSpeed =
            2f * distance / duration;
        _knockbackDeceleration =
            _knockbackSpeed / duration;

        ResetInputState();
        MoveDirection = Vector3.zero;

        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, false);
        }
    }

    private void DoKnockbackMovement()
    {
        float deltaTime =
            Mathf.Min(
                Time.deltaTime,
                _knockbackRemainingTime
            );

        if (_characterController.isGrounded &&
            _verticalVelocity.y < 0f)
        {
            _verticalVelocity.y = GroundedGravity;
        }

        _verticalVelocity.y += Gravity * deltaTime;

        float nextSpeed =
            Mathf.Max(
                0f,
                _knockbackSpeed -
                _knockbackDeceleration *
                deltaTime
            );
        float horizontalDistance =
            (_knockbackSpeed + nextSpeed) *
            0.5f *
            deltaTime;

        Vector3 displacement =
            _knockbackDirection *
            horizontalDistance +
            _verticalVelocity * deltaTime;

        _characterController.Move(displacement);

        _knockbackSpeed = nextSpeed;
        _knockbackRemainingTime -= deltaTime;

        if (_knockbackRemainingTime <= 0f)
        {
            _knockbackRemainingTime = 0f;
            _knockbackSpeed = 0f;
        }
    }

    /// <summary>
    /// 移動入力の状態（タメ計測・移動コミット・入力履歴）をアイドルへリセットする。
    /// 入力が無くなった時やロック中に呼び、次の入力開始で再分類させる。
    /// </summary>
    private void ResetInputState()
    {
        _isMoveCommitted = false;
        _turnHoldTimer = 0f;
        _hadInputLastFrame = false;
    }

    /// <summary>
    /// ストレイフ（向き固定移動）入力が押されているかを判定する。
    /// Shift キー（左右どちらでも）を押している間は true を返す。
    /// </summary>
    private bool IsStrafePressed()
    {
        Keyboard keyboard = Keyboard.current;

        // キーボードが接続されていない環境では常に通常移動とする。
        if (keyboard == null)
        {
            return false;
        }

        return keyboard.shiftKey.isPressed;
    }

    private Vector3 GetMoveDirection()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return Vector3.zero;
        }

        Vector2 input = Vector2.zero;

        if (keyboard.wKey.isPressed)
        {
            input.y += 1.0f;
        }

        if (keyboard.sKey.isPressed)
        {
            input.y -= 1.0f;
        }

        if (keyboard.dKey.isPressed)
        {
            input.x += 1.0f;
        }

        if (keyboard.aKey.isPressed)
        {
            input.x -= 1.0f;
        }

        input = Vector2.ClampMagnitude(input, 1.0f);

        return new Vector3(input.x, 0.0f, input.y);
    }

    private void Move(Vector3 moveDirection)
    {
        if (_characterController.isGrounded && _verticalVelocity.y < 0.0f)
        {
            _verticalVelocity.y = GroundedGravity;
        }

        _verticalVelocity.y += Gravity * Time.deltaTime;

        Vector3 horizontalVelocity = moveDirection * _moveSpeed;
        Vector3 velocity = horizontalVelocity + _verticalVelocity;

        _characterController.Move(velocity * Time.deltaTime);
    }

    // 接触した動かせるオブジェクト（デコイ等）を押し出す。
    // CharacterController は標準では Rigidbody を押さないため、共通ヘルパーで押し出しを行う。
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        RigidbodyPushUtil.Push(hit, _rigidbodyPushPower);
    }

    /// <summary>
    /// 指定方向へビジュアルを「すごく素早く」回転させる（補間あり・一定角速度）。
    /// 瞬時スナップではなく _turnSpeedDegPerSec（度/秒）で回すため、振り向きモーションが飛ばない。
    /// 毎フレーム目標方向へ RotateTowards するので、入力を離した後でも回転が完了する。
    /// </summary>
    /// <returns>この呼び出し時点でまだ目標方向に向き切っていない（旋回中）なら true。</returns>
    private bool RotateVisualToward(Vector3 direction)
    {
        if (_visualRoot == null)
        {
            return false;
        }

        if (direction.sqrMagnitude <= MoveInputThresholdSqr)
        {
            return false;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);

        // 回転前の残り角度で「まだ旋回中か」を判定する（旋回中は歩行モーションを流すため）。
        bool stillTurning = Quaternion.Angle(_visualRoot.rotation, targetRotation) > TurnAlignedEpsilonDeg;

        _visualRoot.rotation = Quaternion.RotateTowards(
            _visualRoot.rotation,
            targetRotation,
            _turnSpeedDegPerSec * Time.deltaTime
        );

        return stillTurning;
    }
}
