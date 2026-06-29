using System;
using UnityEngine;

/// <summary>
/// UIウィンドウの共通処理をまとめた抽象クラス。
/// </summary>
public abstract class UIWindowBase : MonoBehaviour, IUIWindow
{
    /// <summary>
    /// このUIのRoot GameObject。
    /// 通常は自分自身を指定する。
    /// </summary>
    [SerializeField] private GameObject _rootObject;

    /// <summary>
    /// 現在UIが開いているか。
    /// </summary>
    public bool IsOpen => _rootObject != null && _rootObject.activeSelf;

    /// <summary>
    /// UIが開ける状態か。
    /// 必要なら派生クラスでoverrideする。
    /// </summary>
    public virtual bool CanOpen => true;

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
