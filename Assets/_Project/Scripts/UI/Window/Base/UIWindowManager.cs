using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ゲーム内のUIスタックを管理するクラス。
/// </summary>
public class UIWindowManager : MonoBehaviour
{
    /// <summary>
    /// 開いているUIを保持するスタック。
    /// 一番上が現在操作可能なUIとなる。
    /// </summary>
    private readonly Stack<IUIWindow> _windowStack = new();

    /// <summary>
    /// 現在一番上に表示されているUIを返す。
    /// なければnullを返す。
    /// </summary>
    public IUIWindow CurrentWindow =>
        _windowStack.Count > 0
            ? _windowStack.Peek()
            : null;

    /// <summary>
    /// 何らかのUIが開いているか。
    /// </summary>
    public bool IsAnyWindowOpen => _windowStack.Count > 0;

    /// <summary>
    /// 指定したUIを開く。
    /// </summary>
    public bool OpenWindow(IUIWindow window)
    {
        if (window == null) return false;

        // オープンに成功すれば以下を実行
        if (window.Open())
        {
            _windowStack.Push(window);
            TimeController.Pause();
            return true;
        }
        else return false;
    }

    /// <summary>
    /// 最前面のUIを閉じる。
    /// </summary>
    public bool CloseTopWindow()
    {
        if (_windowStack.Count == 0) return false;

        IUIWindow window = _windowStack.Peek();
        if (window.Close())
        {
            _windowStack.Pop();
        }
        else return false;

        if (_windowStack.Count == 0)
        {
            TimeController.Resume();
        }

        return true;
    }

    /// <summary>
    /// 指定したUIが最前面の場合に限ってそのUIを閉じる。
    /// </summary>
    public bool CloseWindow(IUIWindow window)
    {
        if (_windowStack.Count == 0) return false;
        if (_windowStack.Peek() != window) return false;

        return CloseTopWindow();
    }

    /// <summary>
    /// 指定したUIが最前面かどうかを判定する。
    /// </summary>
    public bool IsTopWindow(IUIWindow window)
    {
        return CurrentWindow == window;
    }
}
