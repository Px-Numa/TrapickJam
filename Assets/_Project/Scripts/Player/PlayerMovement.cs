using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 5.0f;
    [SerializeField] private float _turnSpeed = 15.0f;
    [SerializeField] private Transform _visualRoot;
    // 接触した動かせるオブジェクト（デコイ等）を押し出す目標速度。
    // 小さめにして「重い物をジワジワ押す」感触にする（Inspectorで微調整可）。
    [SerializeField] private float _rigidbodyPushPower = 1.2f;

    // 追加：メグ(white)についているAnimatorを入れる
    [SerializeField] private Animator _animator;

    private CharacterController _characterController;
    private Vector3 _verticalVelocity;

    private const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;

    // 移動入力が「あり」と見なす最小の大きさ（二乗値）。微小なノイズ入力で向きが変わるのを防ぐ。
    private const float MoveInputThresholdSqr = 0.001f;

    // 追加：Animator ControllerのParameter名「IsMoving」に対応
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    public Vector3 MoveDirection { get; private set; }
    public Vector3 LastMoveDirection { get; private set; } = Vector3.forward;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (GameplayLock.IsLocked)
        {
            MoveDirection = Vector3.zero;
            Move(Vector3.zero);

            // 追加：操作不能中は移動アニメーションにしない
            if (_animator != null)
            {
                _animator.SetBool(IsMovingHash, false);
            }

            return;
        }

        MoveDirection = GetMoveDirection();

        // 追加：移動入力があるかどうか
        bool isMoving = MoveDirection.sqrMagnitude > MoveInputThresholdSqr;

        // ストレイフ（Shift押下）中は向きを固定する。
        // LastMoveDirection はトラップ設置方向（TrapPlacementController）にも使われるため、
        // ここを更新しないことで「設置方向を維持したまま移動」が同時に実現される。
        bool isStrafing = IsStrafePressed();

        if (!isStrafing && isMoving)
        {
            LastMoveDirection = MoveDirection.normalized;
        }

        // 移動自体はストレイフ中も通常通り行う（前後・左右・斜めの全方向に移動可能）。
        Move(MoveDirection);

        // ストレイフ中は移動方向ではなく、固定済みの LastMoveDirection（＝設置方向）へ回転を収束させる。
        // 回転は Slerp の平滑補間のため、振り向き途中で Shift を押した場合でも
        // ビジュアルの向きと設置方向が一致するようにする狙い。
        RotateVisual(isStrafing ? LastMoveDirection : MoveDirection);

        // 追加：Animatorへ移動中かどうかを送る
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, isMoving);
        }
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

    private void RotateVisual(Vector3 moveDirection)
    {
        if (_visualRoot == null)
        {
            return;
        }

        if (moveDirection.sqrMagnitude <= MoveInputThresholdSqr)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);

        _visualRoot.rotation = Quaternion.Slerp(
            _visualRoot.rotation,
            targetRotation,
            _turnSpeed * Time.deltaTime
        );
    }
}