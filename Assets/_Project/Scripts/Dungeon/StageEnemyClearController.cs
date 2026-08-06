using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StageEnemyClearController : MonoBehaviour
{
    [Header("Clear Targets")]
    [SerializeField] private EnemyController[] _targetEnemies;

    [Header("Door")]
    [SerializeField] private Animator _doorAnimator;
    [SerializeField] private string _openTriggerName = "Open";

    [Header("Door Collision")]
    [SerializeField] private Collider _playerBlocker;
    [SerializeField] private Collider _enemyBlocker;

    private readonly HashSet<EnemyController> _remainingEnemies =
        new HashSet<EnemyController>();
    private bool _hasValidTargets;
    private bool _isCleared;

    public bool IsCleared => _isCleared;
    public int RemainingEnemyCount => _remainingEnemies.Count;

    private void OnEnable()
    {
        if (!ValidateReferences())
        {
            enabled = false;
            return;
        }

        if (_isCleared)
        {
            OpenDoor();
            return;
        }

        SetDoorCollisionForClosedState();
        RegisterTargetEnemies();
        EvaluateClearCondition();
    }

    private void OnDisable()
    {
        UnsubscribeFromEnemies();
    }

    private bool ValidateReferences()
    {
        if (_doorAnimator == null)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "ドアのAnimatorが設定されていません。",
                this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(_openTriggerName))
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "ドアを開くAnimator Trigger名が設定されていません。",
                this);
            return false;
        }

        if (!HasAnimatorTrigger(_openTriggerName))
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                $"AnimatorにTrigger '{_openTriggerName}' がありません。",
                this);
            return false;
        }

        if (_playerBlocker == null || _enemyBlocker == null)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "プレイヤー用とモンスター用のColliderを設定してください。",
                this);
            return false;
        }

        if (_playerBlocker == _enemyBlocker)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "プレイヤー用とモンスター用には別々のColliderが必要です。",
                this);
            return false;
        }

        if (_targetEnemies == null || _targetEnemies.Length == 0)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "クリア対象の敵が設定されていません。",
                this);
            return false;
        }

        return true;
    }

    private void RegisterTargetEnemies()
    {
        _remainingEnemies.Clear();
        _hasValidTargets = false;

        foreach (EnemyController enemy in _targetEnemies)
        {
            if (enemy == null)
            {
                continue;
            }

            _hasValidTargets = true;

            if (enemy.IsDead || !_remainingEnemies.Add(enemy))
            {
                continue;
            }

            enemy.OnDied += HandleEnemyDied;
        }

        if (!_hasValidTargets)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "有効なクリア対象の敵が1体もありません。",
                this);
        }
    }

    private void HandleEnemyDied()
    {
        RemoveDefeatedEnemies();
        EvaluateClearCondition();
    }

    private void RemoveDefeatedEnemies()
    {
        _remainingEnemies.RemoveWhere(enemy =>
        {
            if (enemy == null)
            {
                return true;
            }

            if (!enemy.IsDead)
            {
                return false;
            }

            enemy.OnDied -= HandleEnemyDied;
            return true;
        });
    }

    private void EvaluateClearCondition()
    {
        if (!_hasValidTargets ||
            _remainingEnemies.Count > 0 ||
            _isCleared)
        {
            return;
        }

        _isCleared = true;
        OpenDoor();
    }

    private void OpenDoor()
    {
        // ドアが完全に開くまでは両方のColliderを残す。
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = true;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }

        if (_doorAnimator != null)
        {
            int openTriggerHash =
                Animator.StringToHash(_openTriggerName);

            _doorAnimator.ResetTrigger(openTriggerHash);
            _doorAnimator.SetTrigger(openTriggerHash);
        }
    }

    private void SetDoorCollisionForClosedState()
    {
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = true;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }

    private void SetDoorCollisionForOpenState()
    {
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = false;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }

    private bool HasAnimatorTrigger(string triggerName)
    {
        foreach (AnimatorControllerParameter parameter in
            _doorAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger &&
                parameter.name == triggerName)
            {
                return true;
            }
        }

        return false;
    }

    private void UnsubscribeFromEnemies()
    {
        foreach (EnemyController enemy in _remainingEnemies)
        {
            if (enemy != null)
            {
                enemy.OnDied -= HandleEnemyDied;
            }
        }

        _remainingEnemies.Clear();
    }

    public void CompleteDoorOpening()
    {
        if (!_isCleared)
        {
            return;
        }

        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = false;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }
}
