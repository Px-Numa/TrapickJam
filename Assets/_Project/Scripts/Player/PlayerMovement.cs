using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 5.0f;
    [SerializeField] private float _turnSpeed = 15.0f;
    [SerializeField] private Transform _visualRoot;

    private CharacterController _characterController;
    private Vector3 _verticalVelocity;

    private const float Gravity = -20.0f;
    private const float GroundedGravity = -1.0f;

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
            return;
        }

        MoveDirection = GetMoveDirection();

        if (MoveDirection.sqrMagnitude > 0.001f)
        {
            LastMoveDirection = MoveDirection.normalized;
        }

        Move(MoveDirection);
        RotateVisual(MoveDirection);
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

    private void RotateVisual(Vector3 moveDirection)
    {
        if (_visualRoot == null)
        {
            return;
        }

        if (moveDirection.sqrMagnitude <= 0.001f)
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
