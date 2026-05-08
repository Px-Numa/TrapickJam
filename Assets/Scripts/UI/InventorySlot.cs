using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    InventoryModel _model;
    int _index;
    bool _isItembar;
    Image _slotImage; //スロットイメージ
    Color _originalColor; //スロットのデフォルトカラー
    Color _focusColor = Color.yellow; //スロットのフォーカス時のカラー
    Image _itemImage; //アイテムイメージ
    Transform _dragParent;
    GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像

    void Awake()
    {
        _slotImage = GetComponent<Image>(); //スロットイメージを取得
        _originalColor = _slotImage.color; //デフォルトカラーを取得
        _itemImage = transform.Find("ItemImage").GetComponent<Image>(); //スロット中のアイテムイメージを取得
        _dragParent = GameObject.Find("Canvas").transform; // ドラッグ中のアイコンの親としてCanvasを取得
    }

    public void SetInfo(InventoryModel model, int index, bool isItembar)
    {
        _model = model;
        _index = index;
        _isItembar = isItembar;
    }

    public void Refresh()
    {
        //自身の位置に応じたアイテムの格納状態を取得・更新
        Sprite item = _isItembar ? _model.ItembarItems[_index] : _model.InventoryItems[_index]; 
        _itemImage.sprite = item;
        _itemImage.enabled = (item != null);
    }

    // フォーカス時にスロットを強調
    public void OnPointerEnter(PointerEventData eventData) => _slotImage.color = _focusColor;
    public void OnPointerExit(PointerEventData eventData) => _slotImage.color = _originalColor;

    // --- ドラッグ開始 ---
    public void OnBeginDrag(PointerEventData eventData)
    {
        Sprite item = _isItembar ? _model.ItembarItems[_index] : _model.InventoryItems[_index];
        if (item == null) return; //空ならスキップ

        _dragIcon = new GameObject("DragIcon"); 
        _dragIcon.transform.SetParent(_dragParent);
        _dragIcon.AddComponent<Image>().sprite = item;
        _dragIcon.GetComponent<Image>().raycastTarget = false;
    }

    // --- ドラッグ中 ---
    public void OnDrag(PointerEventData eventData)
    {
        if (_dragIcon != null) _dragIcon.transform.position = eventData.position;
    }

    // --- ドラッグ終了 ---
    public void OnEndDrag(PointerEventData eventData)
    {
        if (_dragIcon != null) Destroy(_dragIcon);
    }

    // --- 自身の上にアイテムがドロップされたとき ---
    public void OnDrop(PointerEventData eventData)
    {
        InventorySlot from = eventData.pointerDrag?.GetComponent<InventorySlot>(); //ドロップされたスロット
        if (from == null) return;

        // データを入れ替える
        _model.SwapItems(
            from._isItembar, from._index,
            _isItembar, _index
        );
    }
}
