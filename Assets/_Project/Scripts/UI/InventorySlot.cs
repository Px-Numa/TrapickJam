using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System;

public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler
{
    private InventoryModel _model;
    private int _index;
    private bool _isHotbar;
    private Color _focusColor = Color.yellow; //フォーカス（ホバー）時の強調枠の色
    [SerializeField] private Image _itemImage; //アイテムイメージ
    [SerializeField] private Image _categoryBorder; //分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    [SerializeField] private Image _focusHighlight; //ホバー時にスロット外周へ表示する強調枠。CategoryBorderの外側・奥に配置し色は_focusColorでtint
    private TextMeshProUGUI _countText; //所持数テキスト
    private Transform _dragParent;
    private GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像
    private Image _statusItemImage;
    private TMP_Text _statusItemName;
    private TMP_Text _statusItemParameter;
    private TMP_Text _statusItemExplanation;

    private void Awake()
    {
        _dragParent = transform.root;

        // CountTextはUI Prefabの追加が後でもコンパイル・実行できるよう任意参照にする。
        Transform countTextTransform = transform.Find("CountText");
        if (countTextTransform != null)
        {
            _countText = countTextTransform.GetComponent<TextMeshProUGUI>();
        }

        // ステータス画面のオブジェクトを取得
        _statusItemImage = GameObject.Find("StatusItemImage").GetComponent<Image>();
        _statusItemName = GameObject.Find("ItemName").GetComponent<TMP_Text>();
        _statusItemParameter = GameObject.Find("Parameter").GetComponent<TMP_Text>();
        //_statusItemExplanation = GameObject.Find("Explanation").GetComponent<TMP_Text>();

        _statusItemImage.sprite = null;
        _statusItemImage.enabled = false;
    }

    /// <summary>
    /// インベントリモデル、自身の配置位置、自身がアイテムバーのスロットか否かを設定する。
    /// </summary>
    public void SetInfo(InventoryModel model, int index, bool isHotbar)
    {
        _model = model;
        _index = index;
        _isHotbar = isHotbar;
    }

    public void Refresh()
    {
        TrapSlot slot = GetSlot();
        TrapInstance def = slot != null && !slot.IsEmpty ? slot.TrapPrefab : null;
        Sprite item = def != null ? def.Icon : null;

        _itemImage.sprite = item;
        _itemImage.enabled = item != null;

        // 分類枠の表示更新（HUDSlot／InventorySlot 共通ロジックに委譲）
        SlotCategoryBorder.Apply(_categoryBorder, def, _model);

        RefreshCount(slot);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_focusHighlight != null)
        {
            _focusHighlight.color = _focusColor;
            _focusHighlight.enabled = true;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_focusHighlight != null)
        {
            _focusHighlight.enabled = false;
        }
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
    private TrapSlot GetSlot()
    {
        if (_model == null) return null;
        
        return _isHotbar
            ? _model.GetHotbarSlot(_index)
            : _model.GetInventorySlot(_index);
    }

    private void RefreshCount(TrapSlot slot)
    {
        if (_countText == null) return;
        

        bool shouldShow = slot != null && !slot.IsEmpty && slot.Count > 1;
        _countText.gameObject.SetActive(shouldShow);
        _countText.text = shouldShow ? slot.Count.ToString() : "";
    }
}
