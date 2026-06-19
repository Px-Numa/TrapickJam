/// <summary>
/// HUD上のスロット(アイテムバーのスロット)にアタッチするコンポーネント。
/// </summary>
public class HUDSlot : BaseSlot
{
    private bool _isFocused; //自身が選択されているかどうか

    protected override void Awake()
    {
        base.Awake();
        _isFocused = false;
    }

    /// <summary>
    /// _modelから自身の情報を取得する。
    /// </summary>
    /// <returns></returns>
    protected override TrapSlot GetSlot()
    {
        return _model?.GetHotbarSlot(_index);
    }

    /// <summary>
    /// スロットの選択状態を切り替える。
    /// </summary>
    public void SwitchFocus()
    {
        // 選択状態をトグルし、外周の強調枠の表示を切り替える（全面tintは廃止し外周フレーム方式へ）
        _isFocused = !_isFocused;
        SetFocus(_isFocused);
    }
}