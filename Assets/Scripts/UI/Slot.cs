using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

public class Slot : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    ItembarModel model;
    int index;
    bool isItembar;

    public Image image;
    Transform dragParent;
    GameObject dragIcon; //ドラッグ時にマウスに追従するアイテム画像

    void Awake()
    {
        image = transform.Find("ItemImage").GetComponent<Image>(); //スロット中のアイテムイメージを取得
        dragParent = GameObject.Find("Canvas").transform; // ドラッグ中のアイコンの親としてCanvasを取得
        Debug.Log(image.gameObject.name); //ItemImageと出る
    }

    public void SetInfo(ItembarModel m, int i, bool a)
    {
        model = m;
        index = i;
        isItembar = a;
        Debug.Log(image);
    }

    public void Refresh()
    {
        //自身の位置に応じたアイテムの格納状態を取得・更新
        Sprite item = isItembar ? model.itembarItems[index] : model.inventoryItems[index]; 
        //Debug.Log(image);
        image.sprite = item;
        image.enabled = (item != null);
    }

    // --- ドラッグ開始 ---
    public void OnBeginDrag(PointerEventData eventData)
    {
        Sprite item = isItembar ? model.itembarItems[index] : model.inventoryItems[index];
        if (item == null) return; //空ならスキップ

        dragIcon = new GameObject("DragIcon"); 
        dragIcon.transform.SetParent(dragParent);
        dragIcon.AddComponent<Image>().sprite = item;
        dragIcon.GetComponent<Image>().raycastTarget = false;
    }

    // --- ドラッグ中 ---
    public void OnDrag(PointerEventData eventData)
    {
        if (dragIcon != null) dragIcon.transform.position = eventData.position;
    }

    // --- ドラッグ終了 ---
    public void OnEndDrag(PointerEventData eventData)
    {
        if (dragIcon != null) Destroy(dragIcon);
    }

    // --- 自身の上にアイテム画像がドロップされたとき ---
    public void OnDrop(PointerEventData eventData)
    {
        Slot from = eventData.pointerDrag?.GetComponent<Slot>(); //ドロップされたスロット
        if (from == null) return;

        // データを入れ替える
        Sprite fromItem = from.isItembar ? from.model.itembarItems[from.index] : from.model.inventoryItems[from.index];
        Sprite toItem = isItembar ? model.itembarItems[index] : model.inventoryItems[index];

        if (from.isItembar) from.model.itembarItems[from.index] = toItem;
        else                from.model.inventoryItems[from.index] = toItem;

        if (isItembar) model.itembarItems[index] = fromItem;
        else           model.inventoryItems[index] = fromItem;

        // UI 更新
        //FindObjectOfType<InventoryController>().Refresh();
        this.Refresh();
        from.Refresh();
    }
}
