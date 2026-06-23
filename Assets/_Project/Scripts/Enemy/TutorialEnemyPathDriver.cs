using System;
using UnityEngine;

[RequireComponent(typeof(EnemyController), typeof(CharacterController))]
public sealed class TutorialEnemyPathDriver : MonoBehaviour
{
    private EnemyController _enemy;
    private CharacterController _characterController;
    private ComboTracker _comboTracker;
    private Vector3 _goal;
    private float _speed;
    private bool _isMoving;

    public event Action GoalReached;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _characterController = GetComponent<CharacterController>();
        _comboTracker = GetComponent<ComboTracker>();
    }

    public void Initialize(Vector3 goal, float speed)
    {
        _goal = goal;
        _speed = Mathf.Max(0.1f, speed);
        _isMoving = false;
        _enemy.enabled = false;
    }

    public void BeginMoving()
    {
        _isMoving = true;
    }

    private void Update()
    {
        if (!_isMoving)
        {
            return;
        }

        if (_comboTracker != null && _comboTracker.CurrentCombo > 0)
        {
            _isMoving = false;
            _enemy.enabled = true;
            return;
        }

        Vector3 offset = _goal - transform.position;
        offset.y = 0f;

        if (offset.sqrMagnitude <= 0.04f)
        {
            _isMoving = false;
            GoalReached?.Invoke();
            return;
        }

        Vector3 direction = offset.normalized;
        _characterController.Move(direction * (_speed * Time.deltaTime));

        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
