using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the decoy as a dedicated slot to the left of the trap hotbar.
/// The slot is intentionally independent from InventoryModel and hotbar selection.
/// </summary>
public sealed class DecoyHUDDisplay : MonoBehaviour
{
    [SerializeField] private RectTransform _itemBar;
    [SerializeField] private Vector2 _slotSize = new Vector2(108f, 108f);
    [SerializeField, Min(0f)] private float _gap = 28f;
    [SerializeField, Range(0f, 1f)] private float _unavailableAlpha = 0.28f;
    [SerializeField] private TMP_FontAsset _font;

    private DecoySpawner _spawner;
    private CanvasGroup _iconCanvasGroup;
    private Image _iconImage;
    private DecoySpawner.AvailabilityState _lastState;
    private bool _hasState;

    private void Start()
    {
        BuildSlot();
        FindSpawner();
        Refresh();
    }

    private void Update()
    {
        if (_spawner == null)
        {
            FindSpawner();
        }

        Refresh();
    }

    private void FindSpawner()
    {
        _spawner = FindFirstObjectByType<DecoySpawner>(FindObjectsInactive.Include);
        _hasState = false;

        if (_iconImage != null && _spawner != null && _spawner.DecoyPrefab != null)
        {
            // デコイは正面が分かるよう、正面上方から撮影する。
            _iconImage.sprite = TrapIconProvider.GetIcon(
                _spawner.DecoyPrefab.gameObject,
                new Vector3(0f, 0.3f, -1f));
            _iconImage.preserveAspect = true;
        }
    }

    private void Refresh()
    {
        DecoySpawner.AvailabilityState state = _spawner != null
            ? _spawner.CurrentAvailability
            : DecoySpawner.AvailabilityState.Cooldown;

        if (_hasState && state == _lastState)
        {
            return;
        }

        _hasState = true;
        _lastState = state;

        if (_iconCanvasGroup != null)
        {
            _iconCanvasGroup.alpha = state == DecoySpawner.AvailabilityState.Ready
                ? 1f
                : _unavailableAlpha;
        }
    }

    private void BuildSlot()
    {
        if (_itemBar == null)
        {
            Transform itemBar = transform.Find("ItemBar");
            _itemBar = itemBar as RectTransform;
        }

        GameObject slot = CreateUIObject("DecoySlot", transform);
        RectTransform slotRect = slot.GetComponent<RectTransform>();
        slotRect.anchorMin = new Vector2(0.5f, 0f);
        slotRect.anchorMax = new Vector2(0.5f, 0f);
        slotRect.pivot = new Vector2(1f, 0.5f);
        slotRect.sizeDelta = _slotSize;

        float itemBarY = _itemBar != null ? _itemBar.anchoredPosition.y : 100f;
        float hotbarWidth = GetHotbarWidth();
        slotRect.anchoredPosition = new Vector2(
            -hotbarWidth * 0.5f - _gap,
            itemBarY);

        Image border = slot.AddComponent<Image>();
        border.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        border.type = Image.Type.Sliced;
        border.color = new Color(0.95f, 0.79f, 0.31f, 0.95f);
        border.raycastTarget = false;

        GameObject backgroundObject = CreateUIObject("Background", slot.transform);
        Stretch(backgroundObject.GetComponent<RectTransform>(), 5f);
        Image background = backgroundObject.AddComponent<Image>();
        background.color = new Color(0.12f, 0.09f, 0.07f, 0.9f);
        background.raycastTarget = false;

        GameObject iconRoot = CreateUIObject("DecoyIcon", slot.transform);
        Stretch(iconRoot.GetComponent<RectTransform>(), 10f);
        _iconCanvasGroup = iconRoot.AddComponent<CanvasGroup>();
        _iconImage = iconRoot.AddComponent<Image>();
        _iconImage.color = Color.white;
        _iconImage.preserveAspect = true;
        _iconImage.raycastTarget = false;

        TextMeshProUGUI keyText = CreateText("Key", slot.transform, "Q", 24f);
        keyText.font = _font;
        RectTransform keyRect = keyText.rectTransform;
        keyRect.anchorMin = new Vector2(0f, 0f);
        keyRect.anchorMax = new Vector2(0f, 0f);
        keyRect.pivot = new Vector2(0f, 0f);
        keyRect.anchoredPosition = new Vector2(8f, 5f);
        keyRect.sizeDelta = new Vector2(30f, 30f);
        keyText.alignment = TextAlignmentOptions.BottomLeft;
    }

    private float GetHotbarWidth()
    {
        if (_itemBar == null)
        {
            return 0f;
        }

        GridLayoutGroup grid = _itemBar.GetComponent<GridLayoutGroup>();
        InventoryModelProvider provider =
            FindFirstObjectByType<InventoryModelProvider>(FindObjectsInactive.Include);
        int count = provider != null && provider.Model != null
            ? provider.Model.HotbarSlotCount
            : 0;

        float cellWidth = grid != null && grid.cellSize.x > 0f
            ? grid.cellSize.x
            : _slotSize.x;
        float spacing = grid != null ? grid.spacing.x : 0f;
        return count * cellWidth + Mathf.Max(0, count - 1) * spacing;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject result = new GameObject(name, typeof(RectTransform));
        result.layer = 5;
        result.transform.SetParent(parent, false);
        return result;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string value,
        float fontSize)
    {
        GameObject textObject = CreateUIObject(name, parent);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}
