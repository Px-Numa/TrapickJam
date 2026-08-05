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

    public void RequestReset()
    {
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
