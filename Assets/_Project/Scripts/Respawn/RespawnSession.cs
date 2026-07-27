using System;
using UnityEngine;

public static class RespawnSession
{
    private static RespawnData _checkpoint;
    private static bool _hasCheckpoint;
    private static bool _respawnRequested;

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
            rotation);
        _hasCheckpoint = true;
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

    public static void ClearCheckpoint()
    {
        _checkpoint = default;
        _hasCheckpoint = false;
        _respawnRequested = false;
    }
}
