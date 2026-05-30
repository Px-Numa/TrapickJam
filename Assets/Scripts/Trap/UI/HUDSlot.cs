using UnityEngine;
using UnityEngine.UI;

public class HUDSlot : MonoBehaviour
{
    private InventoryModel _model;
    private int _index;
    private Image _slotImage; //スロットイメージ
    private Color _originalColor; //スロットのデフォルトカラー
    private Color _focusColor = Color.green; //スロットのフォーカス時のカラー
    private Image _itemImage; //アイテムイメージ
    [SerializeField] private Image _categoryBorder; //分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    private bool _isFocused; //自身が選択されているかどうか

    private void Awake()
    {
        _isFocused = false; //選択はされていない状態
        _slotImage = GetComponent<Image>(); //スロットイメージを取得
        _originalColor = _slotImage.color; //デフォルトカラーを取得
        _itemImage = transform.Find("ItemImage").GetComponent<Image>(); //アイテムイメージを取得
    }

    public void SetInfo(InventoryModel model, int index)
    {
        _model = model;
        _index = index;
    }

    public void Refresh()
    {
        //自身の位置に応じたアイテムの格納状態を取得・更新
        TrapInstance def = _model.ItembarItems[_index];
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

    public void SwitchFocus()
    {
        //スロットの選択状態を切り替える
        if (_isFocused) _slotImage.color = _originalColor;  //選択解除
        else            _slotImage.color = _focusColor; //選択
        _isFocused = !_isFocused;
    }
}
