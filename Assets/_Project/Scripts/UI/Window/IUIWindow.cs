using System;

/// <summary>
/// UIManagerが管理するUIウィンドウの共通インターフェース。
/// </summary>
public interface IUIWindow
{
    /// <summary>
    /// 現在UIが開いているかどうか。
    /// </summary>
    public bool IsOpen { get; }

    /// <summary>
    /// UIを開く。
    /// </summary>
    public void Open();

    /// <summary>
    /// UIを閉じる。
    /// </summary>
    public void Close();

    /// <summary>
    /// このUIが現在開ける状態か。
    /// </summary>
    public bool CanOpen { get; }

    /// <summary>
    /// UIが開かれた時に通知されるイベント。
    /// </summary>
    public event Action Opened;

    /// <summary>
    /// UIが閉じられた時に通知されるイベント。
    /// </summary>
    public event Action Closed;
}
