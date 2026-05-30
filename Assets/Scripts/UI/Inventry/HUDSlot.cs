using UnityEngine;
using UnityEngine.UI;

public class HUDSlot : MonoBehaviour
{
    private InventoryModel _model;
    private int _index;
    [SerializeField] private Color _focusColor = Color.green; //フォーカス（選択）時の強調枠の色。既定は緑。Inspectorで調整可
    private Image _itemImage; //アイテムイメージ
    [SerializeField] private Image _categoryBorder; //分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    [SerializeField] private Image _focusHighlight; //フォーカス（選択）時にスロット外周へ表示する強調枠。CategoryBorderの外側・奥に配置し、色は_focusColorでtintする
    private bool _isFocused; //自身が選択されているかどうか

    private void Awake()
    {
        _isFocused = false; //選択はされていない状態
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

        // 分類枠の表示更新（HUDSlot／InventorySlot 共通ロジックに委譲）
        SlotCategoryBorder.Apply(_categoryBorder, def, _model);
    }

    public void SwitchFocus()
    {
        //スロットの選択状態を切り替え、外周の強調枠の表示をトグルする
        _isFocused = !_isFocused;
        if (_focusHighlight != null)
        {
            _focusHighlight.color = _focusColor;  //強調色（緑）でtint
            _focusHighlight.enabled = _isFocused; //選択中のみ表示
        }
    }
}
