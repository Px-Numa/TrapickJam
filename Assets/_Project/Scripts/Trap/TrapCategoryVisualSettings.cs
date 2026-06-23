using UnityEngine;

[CreateAssetMenu(menuName = "Game/Trap Category Visual Settings")]
public class TrapCategoryVisualSettings : ScriptableObject
{
    [Header("Drop Glow Colors")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _finishColor = new Color(1f, 0.1f, 0.1f, 1f);
    [ColorUsage(true, true)]
    [SerializeField] private Color _moveColor = new Color(0.1f, 0.35f, 1f, 1f);
    [ColorUsage(true, true)]
    [SerializeField] private Color _fallbackColor = Color.white;

    public Color GetDropGlowColor(TrapInstance.TrapCategory category)
    {
        return category switch
        {
            TrapInstance.TrapCategory.Finish => _finishColor,
            TrapInstance.TrapCategory.Move => _moveColor,
            _ => _fallbackColor
        };
    }
}
