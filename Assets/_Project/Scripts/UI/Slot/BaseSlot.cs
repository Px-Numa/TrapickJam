using UnityEngine;
using UnityEngine.UI;
using TMPro;

public abstract class BaseSlot : MonoBehaviour
{
    /// <summary>
    /// InventoryModelProviderが生成するインベントリモデル。
    /// </summary>
    protected InventoryModel _model;
    /// <summary>
    /// スロット群の中の自身の位置(何番目のスロットか)。
    /// </summary>
    protected int _index;
    /// <summary>
    /// 自身がアイテムバーのスロットか否か
    /// </summary>
    protected bool _isHotbar;

    /// <summary>
    /// スロットにアイテム画像を表示するためのImageコンポーネント。
    /// </summary>
    [SerializeField] protected Image _itemImage;
    /// <summary>
    /// 罠の分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    /// </summary>
    [SerializeField] protected Image _categoryBorder;
    /// <summary>
    /// スロットのアイテム数を表示するためのテキストコンポーネント。
    /// </summary>
    [SerializeField] protected TextMeshProUGUI _countText;
    /// <summary>
    /// スロットが選択されている時に外周に表示される強調枠。
    /// CategoryBorderの外側・奥に配置し色は_focusColorでtint
    /// </summary>
    [SerializeField] protected Image _focusHighlight; 
    /// <summary>
    /// スロットが選択されている時の色。
    /// </summary>
    [SerializeField] protected Color _focusColor = Color.white;

    protected virtual void Awake()
    {
        if (_focusHighlight != null)
        {
            _focusHighlight.color = _focusColor;
            _focusHighlight.enabled = false;
        }

        if (_countText != null)
        {
            _countText.fontStyle |= FontStyles.Bold;
        }
    }

    /// <summary>
    /// 外部から自身の情報を設定する。
    /// </summary>
    /// <param name="model">インベントリモデル</param>
    /// <param name="index">自身が何番目のスロットか</param>
    /// <param name="isHotbar">自身はアイテムバーのスロットか否か</param>
    public virtual void SetInfo(InventoryModel model, int index, bool isHotbar)
    {
        _model = model;
        _index = index;
        _isHotbar = isHotbar;
    }

    /// <summary>
    /// _modelから自身の現在の状態を取得する。
    /// 派生クラスが Hotbar/Inventory のどちらを参照するかを決める。
    /// </summary>
    protected abstract TrapSlot GetSlot();

    /// <summary>
    /// インベントリモデルから自身の情報を取得し、表示を更新する。
    /// </summary>
    public virtual void Refresh()
    {
        TrapSlot slot = GetSlot();
        TrapInstance def = slot != null && !slot.IsEmpty ? slot.TrapPrefab : null;
        Sprite icon = TrapIconProvider.GetIcon(def);

        _itemImage.sprite = icon;
        _itemImage.enabled = icon != null;

        SlotCategoryBorder.Apply(_categoryBorder, def, _model);

        RefreshCount(slot);
    }

    /// <summary>
    /// スロット中のアイテムの所持数表示を更新する。
    /// </summary>
    protected void RefreshCount(TrapSlot slot)
    {
        if (_countText == null) return;

        bool shouldShow = slot != null && !slot.IsEmpty && slot.Count > 1;
        _countText.gameObject.SetActive(shouldShow);
        _countText.text = shouldShow ? slot.Count.ToString() : "";
    }

    /// <summary>
    /// スロットの選択状態を設定する。
    /// </summary>
    protected void SetFocus(bool focused)
    {
        if (_focusHighlight != null)  _focusHighlight.enabled = focused;
        
    }
}
