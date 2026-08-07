using System;
using System.Collections.Generic;
using UnityEngine;

public static class RespawnSession
{
    private static RespawnData _checkpoint;
    private static bool _hasCheckpoint;
    private static bool _respawnRequested;
    private static bool _tutorialCompleted;
    private static bool _tutorialSkipRequested;
    private static readonly Dictionary<string, HashSet<string>> _knownEnemyKeysByScene =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    private static readonly Dictionary<string, HashSet<string>> _knownSceneTrapKeysByScene =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

    public static bool HasCheckpoint => _hasCheckpoint;
    public static bool IsRespawnRequested => _respawnRequested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        ClearCheckpoint();
    }

    public static void SaveCheckpoint(
        string sceneName,
        Vector3 position,
        Quaternion rotation)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError(
                "[RespawnSession] シーン名が空のため、チェックポイントを保存できません。");
            return;
        }

        _checkpoint = new RespawnData(
            sceneName,
            position,
            rotation,
            _tutorialCompleted,
            CheckpointStateSnapshot.Capture(sceneName));
        _hasCheckpoint = true;
    }

    public static void MarkTutorialCompleted()
    {
        _tutorialCompleted = true;

        if (_hasCheckpoint)
        {
            _checkpoint = new RespawnData(
                _checkpoint.SceneName,
                _checkpoint.Position,
                _checkpoint.Rotation,
                true,
                _checkpoint.StateSnapshot);
        }
    }

    public static void BeginNewTutorial()
    {
        _tutorialCompleted = false;
    }

    public static bool RequestRespawn()
    {
        if (!_hasCheckpoint)
        {
            Debug.LogWarning(
                "[RespawnSession] チェックポイントがないため、リスポーンを要求できません。");
            return false;
        }

        _respawnRequested = true;
        _tutorialSkipRequested = _checkpoint.TutorialCompleted;
        return true;
    }

    public static bool TryGetRequestedRespawnSceneName(out string sceneName)
    {
        sceneName = null;

        if (!_respawnRequested || !_hasCheckpoint)
        {
            return false;
        }

        sceneName = _checkpoint.SceneName;
        return !string.IsNullOrWhiteSpace(sceneName);
    }

    public static bool TryConsumeTutorialSkip()
    {
        if (!_tutorialSkipRequested)
        {
            return false;
        }

        _tutorialSkipRequested = false;
        return true;
    }

    public static bool TryConsumeRespawn(
        string currentSceneName,
        out RespawnData data)
    {
        data = default;

        if (!_respawnRequested || !_hasCheckpoint)
        {
            return false;
        }

        if (!string.Equals(
                _checkpoint.SceneName,
                currentSceneName,
                StringComparison.Ordinal))
        {
            return false;
        }

        data = _checkpoint;
        _respawnRequested = false;
        return true;
    }

    public static void RegisterEnemy(string sceneName, string enemyKey)
    {
        if (string.IsNullOrWhiteSpace(sceneName)
            || string.IsNullOrWhiteSpace(enemyKey))
        {
            return;
        }

        if (!_knownEnemyKeysByScene.TryGetValue(sceneName, out HashSet<string> keys))
        {
            keys = new HashSet<string>(StringComparer.Ordinal);
            _knownEnemyKeysByScene.Add(sceneName, keys);
        }

        keys.Add(enemyKey);
    }

    public static HashSet<string> GetKnownEnemyKeys(string sceneName)
    {
        if (!_knownEnemyKeysByScene.TryGetValue(sceneName, out HashSet<string> keys))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return new HashSet<string>(keys, StringComparer.Ordinal);
    }

    public static void RegisterSceneTrap(string sceneName, string trapKey)
    {
        if (string.IsNullOrWhiteSpace(sceneName)
            || string.IsNullOrWhiteSpace(trapKey))
        {
            return;
        }

        if (!_knownSceneTrapKeysByScene.TryGetValue(sceneName, out HashSet<string> keys))
        {
            keys = new HashSet<string>(StringComparer.Ordinal);
            _knownSceneTrapKeysByScene.Add(sceneName, keys);
        }

        keys.Add(trapKey);
    }

    public static HashSet<string> GetKnownSceneTrapKeys(string sceneName)
    {
        if (!_knownSceneTrapKeysByScene.TryGetValue(sceneName, out HashSet<string> keys))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return new HashSet<string>(keys, StringComparer.Ordinal);
    }

    public static void ClearCheckpoint()
    {
        _checkpoint = default;
        _hasCheckpoint = false;
        _respawnRequested = false;
        _tutorialCompleted = false;
        _tutorialSkipRequested = false;
        _knownEnemyKeysByScene.Clear();
        _knownSceneTrapKeysByScene.Clear();
    }
}
