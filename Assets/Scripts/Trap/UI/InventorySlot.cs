using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    private InventoryModel _model;
    private int _index;
    private bool _isItembar;
    private Image _slotImage; //スロットイメージ
    private Color _originalColor; //スロットのデフォルトカラー
    private Color _focusColor = Color.yellow; //スロットのフォーカス時のカラー
    private Image _itemImage; //アイテムイメージ
    [SerializeField] private Image _categoryBorder; //分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    private Transform _dragParent;
    private GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像

    private void Awake()
    {
        _slotImage = GetComponent<Image>(); //スロットイメージを取得
        _originalColor = _slotImage.color; //デフォルトカラーを取得
        _itemImage = transform.Find("ItemImage").GetComponent<Image>(); //スロット中のアイテムイメージを取得
        _dragParent = transform.root; // ドラッグ中のアイコンの親としてCanvasを取得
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
        // itembar・inventory ともに TrapInstance を保持するため、どちらも同じ経路で取得できる。
        TrapInstance def = _isItembar ? _model.ItembarItems[_index] : _model.InventoryItems[_index];
        Sprite item = def != null ? def.Icon : null;
        _itemImage.sprite = item;
        _itemImage.enabled = (item != null);

        // 分類枠の表示更新：トラップが入っていれば分類に応じた枠画像を表示し、空スロットなら枠を非表示にする
        if (_categoryBorder != null)
        {
            if (def != null)
            {
                _categoryBorder.sprite = _model.GetCategoryBorderSprite(def.Category);
                _categoryBorder.enabled = true;
            }
            else
            {
                _categoryBorder.enabled = false;
            }
        }
    }

    // フォーカス時にスロットを強調
    public void OnPointerEnter(PointerEventData eventData) => _slotImage.color = _focusColor;
    public void OnPointerExit(PointerEventData eventData) => _slotImage.color = _originalColor;

    // --- ドラッグ開始 ---
    public void OnBeginDrag(PointerEventData eventData)
    {
        TrapInstance def = _isItembar ? _model.ItembarItems[_index] : _model.InventoryItems[_index];
        Sprite item = def != null ? def.Icon : null;
        if (item == null) return; //空ならスキップ

        _itemImage.enabled = false; // 元のスロットの画像を非表示にする

        _dragIcon = new GameObject("DragIcon"); 
        _dragIcon.transform.SetParent(_dragParent, false);
        var img = _dragIcon.AddComponent<Image>();
        img.sprite = item;
        img.raycastTarget = false;

        // ドラッグ時のアイコンサイズを元画像に合わせる
        _dragIcon.GetComponent<RectTransform>().sizeDelta = _itemImage.rectTransform.sizeDelta;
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
        Refresh(); // ドラッグ終了後に元のスロット画像を再表示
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
