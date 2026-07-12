using UnityEngine;

/// <summary>
/// ゲーム全体の時間を管理するクラス。
/// </summary>
public static class TimeController
{
    /// <summary>
    /// 現在のポーズ要求数を保持するフィールド。
    /// 0より大きい場合にポーズ状態とみなす。
    /// </summary>
    private static int _pauseLockCount = 0;
    public static bool IsPaused => _pauseLockCount > 0;

    /// <summary>
    /// ポーズを要求するメソッド。
    /// 呼ばれるたびにロックカウントが増え、1以上ならtimeScaleを0にする。
    /// </summary>
    public static void Pause()
    {
        _pauseLockCount++;
        UpdateTimeScale();
    }

    /// <summary>
    /// ポーズ解除を要求するメソッド。
    /// ロックカウントを減らし、0になったらtimeScaleを1に戻す。
    /// </summary>
    public static void Resume()
    {
        _pauseLockCount = Mathf.Max(0, _pauseLockCount - 1);
        UpdateTimeScale();
    }

    /// <summary>
    /// 現在のロックカウント数に応じてTime.timeScaleを更新する。
    /// </summary>
    private static void UpdateTimeScale()
    {
        Time.timeScale = IsPaused ? 0f : 1f;
    }

    /// <summary>
    /// TimeControllerの内部状態を初期化し、ゲーム時間を通常状態に戻す。
    /// シーン遷移時などに呼び出すことを想定。
    /// </summary>
    public static void Reset()
    {
        _pauseLockCount = 0;
        Time.timeScale = 1f;
    }
}

