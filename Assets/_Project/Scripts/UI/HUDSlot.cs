using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HUDSlot : MonoBehaviour
{
    private InventoryModel _model;
    private int _index;
    private Color _focusColor = Color.green; //フォーカス（選択）時の強調枠の色
    private Image _itemImage; //アイテムイメージ
    /// <summary>
    /// 罠の分類枠イメージ（フィニッシュ／ムーブで画像が切り替わる）
    /// </summary>
    [SerializeField] private Image _categoryBorder;
    /// <summary>
    /// フォーカス時にスロット外周へ表示する強調枠。CategoryBorderの外側・奥に配置し色は_focusColorでtint
    /// </summary>
    [SerializeField] private Image _focusHighlight; 
    private TextMeshProUGUI _countText; //所持数テキスト
    private bool _isFocused; //自身が選択されているかどうか

    private void Awake()
    {
        _isFocused = false;
        _itemImage = transform.Find("ItemImage").GetComponent<Image>();

        // 実装意図:
        // CountTextは既存Prefabにまだ無い可能性があるため、存在する場合だけ所持数を表示する。
        Transform countTextTransform = transform.Find("CountText");
        if (countTextTransform != null)
        {
            _countText = countTextTransform.GetComponent<TextMeshProUGUI>();
        }
    }

    /// <summary>
    /// アイテムバー上の自身の位置とInventoryModelProviderが生成するインベントリモデルを設定する。
    /// </summary>
    public void SetInfo(InventoryModel model, int index)
    {
        _model = model;
        _index = index;
    }

    /// <summary>
    /// インベントリモデルから自身の情報を取得し、表示を更新する。
    /// </summary>
    public void Refresh()
    {
        TrapSlot slot = _model.GetHotbarSlot(_index); //自分のスロットデータを取得
        //null(スロットが空)でないかぎり...
        TrapInstance def = slot != null && !slot.IsEmpty ? slot.TrapPrefab : null; //スロット中の罠情報を取得
        Sprite itemIcon = def != null ? def.Icon : null; //罠情報から罠のアイコンを取得

        _itemImage.sprite = itemIcon; //アイコンをセットし、
        _itemImage.enabled = itemIcon != null; //表示する。

        // 分類枠の表示更新（HUDSlot／InventorySlot 共通ロジックに委譲）
        SlotCategoryBorder.Apply(_categoryBorder, def, _model);

        RefreshCount(slot);
    }

    /// <summary>
    /// スロットの選択状態を切り替える。
    /// </summary>
    public void SwitchFocus()
    {
        // 選択状態をトグルし、外周の強調枠の表示を切り替える（全面tintは廃止し外周フレーム方式へ）
        _isFocused = !_isFocused;
        if (_focusHighlight != null)
        {
            _focusHighlight.color = _focusColor;
            _focusHighlight.enabled = _isFocused;
        }
    }

    /// <summary>
    /// 罠の所持数表示を更新する。
    /// </summary>
    private void RefreshCount(TrapSlot slot)
    {
        if (_countText == null) return;
        
        bool shouldShow = slot != null && !slot.IsEmpty && slot.Count > 1;
        _countText.gameObject.SetActive(shouldShow);
        _countText.text = shouldShow ? slot.Count.ToString() : "";
    }
}