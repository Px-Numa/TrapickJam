using UnityEngine;

public class InventoryWindow: UIWindowBase
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIWindowManager _uiManager;

    /// <summary>
    /// UIが開ける状態か？開くことを許可されている状態か？
    /// </summary>
    public override bool CanOpen => true;
    
    public override bool Open()
    {
        return base.Open();
    }

    public override bool Close()
    {
        return base.Close();
    }
}
