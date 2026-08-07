using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;

[DefaultExecutionOrder(-80)]
public sealed class OperationHintDisplay : MonoBehaviour
{
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const string AccentColorTag = "#8EEBFF";

    private static OperationHintDisplay _instance;

    private RectTransform _root;
    private GameObject _placeRow;
    private GameObject _recoverRow;
    private TrapPlacementController _trapPlacement;
    private PlayerMovement _player;
    private float _nextReferenceRefreshTime;
    private static TMP_FontAsset _msgFont;

    public static RectTransform Root => _instance != null ? _instance._root : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance()
    {
        if (_instance != null)
        {
            return;
        }

        GameObject hintObject = new GameObject(nameof(OperationHintDisplay));
        DontDestroyOnLoad(hintObject);
        hintObject.AddComponent<OperationHintDisplay>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        BuildView();
        RefreshReferences();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private async void Start()
    {
        _msgFont = await Addressables.LoadAssetAsync<TMP_FontAsset>(
            "Assets/_Project/Fonts/DotGothic16-Regular SDF.asset"
        ).Task;

        ApplyFontToAllTexts();
    }

    private void ApplyFontToAllTexts()
    {
        foreach (var tmp in GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            tmp.font = _msgFont;
        }
    }



    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= _nextReferenceRefreshTime)
        {
            RefreshReferences();
        }

        bool hasGameplayContext = _player != null || _trapPlacement != null;
        if (_root == null) return;
        if (_root.gameObject.activeSelf != hasGameplayContext)
        {
            _root.gameObject.SetActive(hasGameplayContext);
        }

        bool shouldShowPlace = hasGameplayContext
            && _trapPlacement != null
            && _trapPlacement.HasSelectedTrap;

        if (_placeRow.activeSelf != shouldShowPlace)
        {
            _placeRow.SetActive(shouldShowPlace);
        }

        bool shouldShowRecover = hasGameplayContext
            && _trapPlacement != null
            && _trapPlacement.HasRecoverableTrapTarget;

        if (_recoverRow.activeSelf != shouldShowRecover)
        {
            _recoverRow.SetActive(shouldShowRecover);
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshReferences();
    }

    private void RefreshReferences()
    {
        _player = FindFirstObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        _trapPlacement = FindFirstObjectByType<TrapPlacementController>(FindObjectsInactive.Include);
        _nextReferenceRefreshTime = Time.unscaledTime + 0.75f;
    }

    private void BuildView()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = (int)CanvasLayer.HUD + 5;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;

        _root = CreatePanel(
            "OperationHintPanel",
            transform,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-2f, -330f),
            new Vector2(420f, 166f)
        );
        _root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.38f);

        CreateOperationRow(_root, $"<color={AccentColorTag}>Q</color>で身代わり人形設置", 0);
        CreateOperationRow(_root, $"<color={AccentColorTag}>右クリック/ドラッグ</color>でトラップ回転", 1);
        CreateOperationRow(_root, $"<color={AccentColorTag}>E</color>でインベントリ", 2);
        _placeRow = CreateOperationRow(
            _root,
            $"<color={AccentColorTag}>左クリック</color>でトラップ設置",
            3
        );
        _recoverRow = CreateOperationRow(
            _root,
            $"<color={AccentColorTag}>左クリック長押し</color>で回収",
            4
        );

        _placeRow.SetActive(false);
        _recoverRow.SetActive(false);
        _root.gameObject.SetActive(false);
    }

    private static RectTransform CreatePanel(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        GameObject panelObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.anchorMin = anchorMin;
        panel.anchorMax = anchorMax;
        panel.pivot = pivot;
        panel.anchoredPosition = anchoredPosition;
        panel.sizeDelta = size;

        Image image = panelObject.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = false;

        return panel;
    }

    private static GameObject CreateOperationRow(RectTransform parent, string label, int rowIndex)
    {
        const float rowHeight = 31f;
        const float topPadding = 4f;

        GameObject rowObject = new GameObject($"OperationRow{rowIndex + 1}", typeof(RectTransform));
        rowObject.transform.SetParent(parent, false);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        row.anchorMin = new Vector2(0f, 1f);
        row.anchorMax = new Vector2(1f, 1f);
        row.pivot = new Vector2(0.5f, 1f);
        row.anchoredPosition = new Vector2(0f, -topPadding - rowHeight * rowIndex);
        row.sizeDelta = new Vector2(0f, rowHeight);

        CreateShadowedText(
            row,
            "Label",
            label,
            22f,
            FontStyles.Bold,
            TextAlignmentOptions.Left,
            Vector2.zero,
            Vector2.zero
        );

        return rowObject;
    }

    private static TextMeshProUGUI CreateShadowedText(
        Transform parent,
        string name,
        string value,
        float size,
        FontStyles style,
        TextAlignmentOptions alignment,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        Vector2 shadowOffset = new Vector2(1.1f, -1.1f);
        TextMeshProUGUI shadow = CreateText(parent, $"{name}Shadow", size, style);
        shadow.font = _msgFont;
        shadow.text = value;
        shadow.alignment = alignment;
        shadow.color = new Color(0f, 0f, 0f, 0.78f);
        FillRect(shadow.rectTransform, offsetMin + shadowOffset, offsetMax + shadowOffset);

        TextMeshProUGUI text = CreateText(parent, name, size, style);
        text.font = _msgFont;
        text.text = value;
        text.alignment = alignment;
        text.color = Color.white;
        FillRect(text.rectTransform, offsetMin, offsetMax);
        return text;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, float size, FontStyles style)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        text.margin = Vector4.zero;
        text.richText = true;
        return text;
    }

    private static void FillRect(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
