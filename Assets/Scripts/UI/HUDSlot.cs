using UnityEngine;
using UnityEngine.UI;

public class HUDSlot : MonoBehaviour
{
    InventoryModel _model;
    int _index;
    bool _isItembar;
    Image _slotImage; //スロットイメージ
    Image _itemImage; //アイテムイメージ
    bool _isFocused; //自身が選択されているかどうか

    void Awake()
    {
        _isFocused = false; //選択はされていない状態
        _slotImage = GetComponent<Image>(); //スロットイメージを取得
        _itemImage = transform.Find("ItemImage").GetComponent<Image>(); //アイテムイメージを取得
    }

    public void SetInfo(InventoryModel m, int i)
    {
        _model = m;
        _index = i;
    }

    public void Refresh()
    {
        //自身の位置に応じたアイテムの格納状態を取得・更新
        Sprite item = _model.ItembarItems[_index]; 
        _itemImage.sprite = item;
        _itemImage.enabled = (item != null);
    }

    public void SwitchFocus()
    {
        //スロットの選択状態を切り替える
        if (_isFocused) _slotImage.color = Color.red;  //選択解除
        else            _slotImage.color = Color.green; //選択
        _isFocused = !_isFocused;
    }
}
