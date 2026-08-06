using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StageEnemyClearController : MonoBehaviour
{
    [Header("Clear Targets")]
    [SerializeField] private EnemyController[] _targetEnemies;

    [Header("Exit")]
    [SerializeField] private GameObject _exitBlocker;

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
            SetExitBlocked(false);
            return;
        }

        SetExitBlocked(true);
        RegisterTargetEnemies();
        EvaluateClearCondition();
    }

    private void OnDisable()
    {
        UnsubscribeFromEnemies();
    }

    private bool ValidateReferences()
    {
        if (_exitBlocker == null)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "出口を塞ぐGameObjectが設定されていません。",
                this);
            return false;
        }

        if (_exitBlocker == gameObject)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "Controller自身を出口の壁として指定できません。" +
                "別のステージ管理用GameObjectに配置してください。",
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
        SetExitBlocked(false);
    }

    private void SetExitBlocked(bool blocked)
    {
        if (_exitBlocker != null)
        {
            _exitBlocker.SetActive(blocked);
        }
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
}
