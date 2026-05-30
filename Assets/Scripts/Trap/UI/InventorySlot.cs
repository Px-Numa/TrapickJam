using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    private InventoryModel _model;
    private int _index;
    private bool _isHotbar;
    private bool _isItembar;
    private Image _slotImage; //スロットイメージ
    private Color _originalColor; //スロットのデフォルトカラー
    private Color _focusColor = Color.yellow; //スロットのフォーカス時のカラー
    private Image _itemImage; //アイテムイメージ
    private TextMeshProUGUI _countText; //所持数テキスト
    private Transform _dragParent;
    private GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像

    private void Awake()
    {
        _slotImage = GetComponent<Image>();
        _originalColor = _slotImage.color;
        _itemImage = transform.Find("ItemImage").GetComponent<Image>();
        _dragParent = transform.root;

        // CountTextはUI Prefabの追加が後でもコンパイル・実行できるよう任意参照にする。
        Transform countTextTransform = transform.Find("CountText");
        if (countTextTransform != null)
        {
            _countText = countTextTransform.GetComponent<TextMeshProUGUI>();
        }
    }

    public void SetInfo(InventoryModel model, int index, bool isHotbar)
    {
        _model = model;
        _index = index;
        _isHotbar = isHotbar;
    }

    public void Refresh()
    {
        TrapSlot slot = GetSlot();
        Sprite item = slot != null && !slot.IsEmpty ? slot.TrapPrefab.Icon : null;

        _itemImage.sprite = item;
        _itemImage.enabled = item != null;

        RefreshCount(slot);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _slotImage.color = _focusColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _slotImage.color = _originalColor;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        TrapSlot slot = GetSlot();
        Sprite item = slot != null && !slot.IsEmpty ? slot.TrapPrefab.Icon : null;

        if (item == null)
        {
            return;
        }

        _itemImage.enabled = false;

        _dragIcon = new GameObject("DragIcon");
        _dragIcon.transform.SetParent(_dragParent, false);

        Image image = _dragIcon.AddComponent<Image>();
        image.sprite = item;
        image.raycastTarget = false;

        _dragIcon.GetComponent<RectTransform>().sizeDelta = _itemImage.rectTransform.sizeDelta;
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

        if (from == null)
        {
            return;
        }

        // 実装意図:
        // UI側では移動ルールを判断せず、スロット交換はInventoryModelへ集約する。
        _model.SwapSlots(
            from._isHotbar,
            from._index,
            _isHotbar,
            _index
        );
    }

    private TrapSlot GetSlot()
    {
        if (_model == null)
        {
            return null;
        }

        return _isHotbar
            ? _model.GetHotbarSlot(_index)
            : _model.GetInventorySlot(_index);
    }

    private void RefreshCount(TrapSlot slot)
    {
        if (_countText == null)
        {
            return;
        }

        bool shouldShow = slot != null && !slot.IsEmpty && slot.Count > 1;
        _countText.gameObject.SetActive(shouldShow);
        _countText.text = shouldShow ? slot.Count.ToString() : "";
    }
}