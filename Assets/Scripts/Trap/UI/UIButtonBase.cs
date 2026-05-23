using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// UIボタンの基底クラス。
/// 入力イベントと状態管理のみを担当し、
/// 見た目・アニメーション・サウンドなどはモジュール側に委譲する。
/// </summary>
public class UIButtonBase : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler,
    IPointerClickHandler
{
    /// <summary>
    /// ボタンの状態を表す列挙型。
    /// Normal: 通常状態
    /// Hover: ホバー中
    /// Pressed: 押下中
    /// Disabled: 無効
    /// </summary>
    protected enum ButtonState { Normal, Hover, Pressed, Disabled }

    /// <summary>
    /// 現在のボタン状態。
    /// 状態遷移時には UpdateVisual が呼ばれる。
    /// </summary>
    protected ButtonState CurrentState { get; private set; } = ButtonState.Normal;

    [SerializeField]
    private bool _interactable = true; // Inspector で設定可能な有効/無効フラグ

    /// <summary>
    /// ボタンが押せるかどうか。
    /// 外部から変更可能だが、内部状態は保護される。
    /// </summary>
    public bool Interactable
    {
        get => _interactable;
        set
        {
            _interactable = value;
            SetState(_interactable ? ButtonState.Normal : ButtonState.Disabled);
        }
    }

    /// <summary>
    /// クリック時に呼ばれるイベント。
    /// UnityEvent は Inspector で設定可能なイベントシステム。
    /// </summary>
    [SerializeField]
    private UnityEvent _onClick = new UnityEvent();
    public UnityEvent OnClick => _onClick;

    /// <summary>
    /// ホバー開始イベント。
    /// </summary>
    [SerializeField]
    private UnityEvent _onHoverEnter = new UnityEvent();
    public UnityEvent OnHoverEnter => _onHoverEnter;

    /// <summary>
    /// ホバー終了イベント。
    /// </summary>
    [SerializeField]
    private UnityEvent _onHoverExit = new UnityEvent();
    public UnityEvent OnHoverExit => _onHoverExit;

    /// <summary>
    /// 押下開始イベント。
    /// </summary>
    [SerializeField]
    private UnityEvent _onPressed = new UnityEvent();
    public UnityEvent OnPressed => _onPressed;

    /// <summary>
    /// 押下終了イベント。
    /// </summary>
    [SerializeField]
    private UnityEvent _onReleased = new UnityEvent();
    public UnityEvent OnReleased => _onReleased;

    // ============================
    // 状態遷移処理
    // ============================

    /// <summary>
    /// 状態を変更し、見た目更新フックを呼ぶ。
    /// </summary>
    protected void SetState(ButtonState newState)
    {
        CurrentState = newState;
        UpdateVisual(newState);
    }

    /// <summary>
    /// 状態に応じた見た目更新処理。
    /// 派生クラスやモジュールが override して使用する。
    /// </summary>
    protected virtual void UpdateVisual(ButtonState state) { }

    // ============================
    // 入力イベント
    // ============================

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!Interactable) return;
        SetState(ButtonState.Hover);
        _onHoverEnter.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!Interactable) return;
        SetState(ButtonState.Normal);
        _onHoverExit.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!Interactable) return;
        SetState(ButtonState.Pressed);
        _onPressed.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!Interactable) return;
        SetState(ButtonState.Hover);
        _onReleased.Invoke();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!Interactable) return;
        _onClick.Invoke();
    }
}
