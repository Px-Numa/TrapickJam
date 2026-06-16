using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System;

public class InventorySlot : BaseSlot, 
    IPointerEnterHandler, IPointerExitHandler, 
    IBeginDragHandler, IDragHandler, IEndDragHandler, 
    IDropHandler, IPointerClickHandler
{
    private Transform _dragParent;
    private GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像
    private Image _statusItemImage;
    private TMP_Text _statusItemName;
    private TMP_Text _statusItemParameter;
    private TMP_Text _statusItemExplanation;

    protected override void Awake()
    {
        base.Awake();

        _dragParent = transform.root;

        // ステータス画面のオブジェクトを取得
        _statusItemImage = GameObject.Find("StatusItemImage").GetComponent<Image>();
        _statusItemName = GameObject.Find("ItemName").GetComponent<TMP_Text>();
        _statusItemParameter = GameObject.Find("Parameter").GetComponent<TMP_Text>();
        //_statusItemExplanation = GameObject.Find("Explanation").GetComponent<TMP_Text>();

        _statusItemImage.sprite = null;
        _statusItemImage.enabled = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetFocus(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
       SetFocus(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        TrapSlot slot = GetSlot();
        if (slot!=null && !slot.IsEmpty)
        {
            TrapInstance trapInstance = slot.TrapPrefab;

            _statusItemImage.sprite = trapInstance.Icon;
            _statusItemImage.enabled = trapInstance.Icon != null;
            _statusItemName.SetText(trapInstance.DisplayName);
            _statusItemParameter.SetText("カテゴリ: "+trapInstance.Category.ToString());
            //_statusItemExplanation.SetText(trapInstance.Explanation);
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        TrapSlot slot = GetSlot();
        Sprite itemIcon = slot != null && !slot.IsEmpty ? slot.TrapPrefab.Icon : null;

        if (itemIcon == null) return;

        _itemImage.enabled = false;

        _dragIcon = new GameObject("DragIcon");
        _dragIcon.transform.SetParent(_dragParent, false);

        Image image = _dragIcon.AddComponent<Image>();
        image.sprite = itemIcon;
        image.raycastTarget = false;

        _dragIcon.GetComponent<RectTransform>().sizeDelta = _itemImage.rectTransform.rect.size;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_dragIcon != null)
        {
            _dragIcon.transform.position = eventData.position;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_dragIcon != null)
        {
            Destroy(_dragIcon);
        }

        Refresh();
    }

    public void OnDrop(PointerEventData eventData)
    {
        InventorySlot from = eventData.pointerDrag?.GetComponent<InventorySlot>();

        if (from == null) return;

        // 実装意図:
        // UI側では移動ルールを判断せず、スロット交換はInventoryModelへ集約する。
        _model.SwapSlots(
            from._isHotbar,
            from._index,
            _isHotbar,
            _index
        );
    }

    /// <summary>
    /// 自身の現在の情報を取得する。
    /// </summary>
    protected override TrapSlot GetSlot()
    {   
        return _isHotbar
            ? _model?.GetHotbarSlot(_index)
            : _model?.GetInventorySlot(_index);
    }
}
