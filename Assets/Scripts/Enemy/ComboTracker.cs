using UnityEngine;
using System;

// 敵にアタッチし、ArrowTrapコンボ数を追跡する。
public class ComboTracker : MonoBehaviour
{
    public static event Action<int> OnAnyComboChanged;  // 全敵から発火する静的イベント

    public int CurrentCombo { get; private set; } = 0;

    public void IncrementCombo()
    {
        CurrentCombo++;
        OnAnyComboChanged?.Invoke(CurrentCombo);
    }

    public void ResetCombo()
    {
        if (CurrentCombo == 0) return;
        CurrentCombo = 0;
        OnAnyComboChanged?.Invoke(0);
    }
}
