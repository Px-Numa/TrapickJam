using System;
using UnityEngine;

/// <summary>
/// UIウィンドウの共通処理をまとめた抽象クラス。
/// </summary>
public abstract class UIWindowBase : MonoBehaviour, IUIWindow
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] protected UIWindowManager _uiManager;
    /// <summary>
    /// このUIのRoot GameObject。
    /// 通常は自分自身を指定する。
    /// </summary>
    [SerializeField] protected GameObject _rootObject;

    /// <summary>
    /// 現在UIが開いているか。
    /// </summary>
    public bool IsOpen => _rootObject != null && _rootObject.activeSelf;

    /// <summary>
    /// このUIが現在開ける状態か。
    /// </summary>
    public virtual bool CanOpen { get; set; } = true;

    /// <summary>
    /// UIが開いた時のイベント。
    /// </summary>
    public event Action Opened;

    /// <summary>
    /// UIが閉じた時のイベント。
    /// </summary>
    public event Action Closed;

    protected virtual void Awake()
    {
        if (_rootObject == null)
        {
            _rootObject = gameObject;
        }
        if (_uiManager==null)
        {
            Debug.LogError($"{nameof(UIWindowManager)} が未設定です。", this);
            return;
        }

        _rootObject.SetActive(false);
    }

    public virtual bool Open()
    {
        //次の条件では無効
        if (IsOpen) return false;   //既に開いている
        if (!CanOpen) return false; //開ける状態じゃない

        _rootObject.SetActive(true);
        Opened?.Invoke();
        return true;
    }

    public virtual bool Close()
    {
        //次の条件では無効
        if (!IsOpen) return false; //既に閉じている

        _rootObject.SetActive(false);
        Closed?.Invoke();
        return true;
    }
}
