using System;
using System.Collections.Generic;
using UnityEngine;

public class ComboTracker : MonoBehaviour
{
    public static event Action<int> OnAnyComboChanged;
    public event Action<int> ComboEnded;

    [Min(0.0f)]
    [SerializeField] private float _comboGraceDuration = 0.4f;

    private float _resetTimer;
    // 死亡猶予（赤点滅）中はコンボを維持するため、リセット要求を無視する。
    // 猶予に入る直前に開始済みのリセットタイマーも打ち切る必要があるため、フラグではなくメソッドで制御する。
    private bool _resetHold;

    public int CurrentCombo { get; private set; } = 0;

    private void Awake()
    {
        enabled = false;
    }

    private void Update()
    {
        _resetTimer -= Time.deltaTime;
        if (_resetTimer <= 0f)
        {
            CommitReset();
        }
    }

    public void IncrementCombo()
    {
        enabled = false;
        CurrentCombo++;
        OnAnyComboChanged?.Invoke(CurrentCombo);
    }

    public static int IncrementComboGroup(IReadOnlyList<ComboTracker> trackers)
    {
        if (trackers == null || trackers.Count == 0)
        {
            return 0;
        }

        int activeTrackerCount = 0;
        int maxCombo = 0;
        for (int i = 0; i < trackers.Count; i++)
        {
            ComboTracker tracker = trackers[i];
            if (tracker == null)
            {
                continue;
            }

            activeTrackerCount++;
            maxCombo = Mathf.Max(maxCombo, tracker.CurrentCombo);
        }

        if (activeTrackerCount == 0)
        {
            return 0;
        }

        int groupCombo = maxCombo + activeTrackerCount;
        for (int i = 0; i < trackers.Count; i++)
        {
            ComboTracker tracker = trackers[i];
            if (tracker == null)
            {
                continue;
            }

            tracker.enabled = false;
            tracker.CurrentCombo = groupCombo;
        }

        OnAnyComboChanged?.Invoke(groupCombo);
        return groupCombo;
    }

    /// <summary>
    /// コンボリセットの保留を切り替える。死亡猶予（赤点滅）の開始・終了に合わせて呼ぶ。
    /// 保留を開始した時点で、進行中のリセットタイマーも打ち切る。
    /// </summary>
    public void HoldReset(bool hold)
    {
        _resetHold = hold;

        if (hold)
        {
            enabled = false;
        }
    }

    /// <summary>
    /// 保留を解除し、その場でコンボを 0 に戻す（猶予の終わり＝敵の死亡時に呼ぶ）。
    /// 0.4秒の猶予は挟まず、死亡と同じフレームでコンボ終了を通知する。
    /// </summary>
    public void ReleaseHoldAndReset()
    {
        _resetHold = false;
        CommitReset();
    }

    public void RequestReset()
    {
        if (_resetHold)
        {
            enabled = false;
            return;
        }

        if (CurrentCombo == 0)
        {
            enabled = false;
            return;
        }

        if (enabled)
        {
            return;
        }

        _resetTimer = _comboGraceDuration;
        enabled = true;
    }

    private void CommitReset()
    {
        enabled = false;
        if (CurrentCombo == 0)
        {
            return;
        }

        int endedCombo = CurrentCombo;
        CurrentCombo = 0;
        ComboEnded?.Invoke(endedCombo);
        OnAnyComboChanged?.Invoke(0);
    }
}
