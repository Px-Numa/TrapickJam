using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HUDSlot : MonoBehaviour
{
    private InventoryModel _model;
    private int _index;
    private Image _slotImage; //スロットイメージ
    private Color _originalColor; //スロットのデフォルトカラー
    private Color _focusColor = Color.green; //スロットのフォーカス時のカラー
    private Image _itemImage; //アイテムイメージ
    private TextMeshProUGUI _countText; //所持数テキスト
    private bool _isFocused; //自身が選択されているかどうか

    private void Awake()
    {
        _isFocused = false;
        _slotImage = GetComponent<Image>();
        _originalColor = _slotImage.color;
        _itemImage = transform.Find("ItemImage").GetComponent<Image>();

        // 実装意図:
        // CountTextは既存Prefabにまだ無い可能性があるため、存在する場合だけ所持数を表示する。
        Transform countTextTransform = transform.Find("CountText");
        if (countTextTransform != null)
        {
            _countText = countTextTransform.GetComponent<TextMeshProUGUI>();
        }
    }

    public void SetInfo(InventoryModel model, int index)
    {
        _model = model;
        _index = index;
    }

    public void Refresh()
    {
        TrapSlot slot = _model.GetHotbarSlot(_index);
        Sprite item = slot != null && !slot.IsEmpty ? slot.TrapPrefab.Icon : null;

        _itemImage.sprite = item;
        _itemImage.enabled = item != null;

        RefreshCount(slot);
    }

    public void SwitchFocus()
    {
        if (_isFocused)
        {
            _slotImage.color = _originalColor;
        }
        else
        {
            _slotImage.color = _focusColor;
        }

        _isFocused = !_isFocused;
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