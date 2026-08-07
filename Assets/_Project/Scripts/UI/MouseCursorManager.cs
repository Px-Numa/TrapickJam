using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class MouseCursorManager : MonoBehaviour
{
    private const string SettingsResourcePath = "MouseCursorSettings";
    private const int CursorSortingOrder = 31000;

    public static MouseCursorManager Instance { get; private set; }

    [SerializeField] private MouseCursorSettings _settings;
    [SerializeField, Range(0.5f, 1f)] private float _pressedScale = 0.88f;
    [SerializeField, Min(1f)] private float _pressRecoverSpeed = 18f;

    private Canvas _softwareCursorCanvas;
    private RectTransform _softwareCursorRect;
    private RawImage _softwareCursorImage;
    private int _currentIndex = -1;
    private Texture2D _appliedTexture;
    private Vector2 _appliedHotSpot;
    private Vector2 _appliedDisplaySize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance()
    {
        if (Instance != null)
        {
            return;
        }

        GameObject managerObject = new GameObject(nameof(MouseCursorManager));
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<MouseCursorManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (_settings == null)
        {
            _settings = Resources.Load<MouseCursorSettings>(SettingsResourcePath);
        }

        ApplyDefaultCursor();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ResetCursor();
            Instance = null;
        }
    }

    private void Update()
    {
        if (_settings == null || !_settings.UseCustomCursor)
        {
            return;
        }

        if (_settings.UseSoftwareCursor)
        {
            Cursor.visible = false;
        }

#if UNITY_EDITOR
        if (_settings.CycleKey != KeyCode.None && Input.GetKeyDown(_settings.CycleKey))
        {
            SelectNextCursor();
        }

        MouseCursorSettings.CursorEntry[] cursors = _settings.Cursors;
        if (cursors == null)
        {
            return;
        }

        for (int i = 0; i < cursors.Length; i++)
        {
            KeyCode shortcutKey = cursors[i] != null ? cursors[i].ShortcutKey : KeyCode.None;
            if (shortcutKey != KeyCode.None && Input.GetKeyDown(shortcutKey))
            {
                SetCursor(i);
            }
        }
#endif

        RefreshCurrentCursorIfNeeded();
        UpdateSoftwareCursorPosition();
        UpdateClickReaction();
    }

    public void SetCursor(int index)
    {
        if (_settings == null || !_settings.UseCustomCursor)
        {
            ResetCursor();
            return;
        }

        MouseCursorSettings.CursorEntry[] cursors = _settings.Cursors;
        if (cursors == null || cursors.Length == 0)
        {
            ResetCursor();
            return;
        }

        int clampedIndex = Mathf.Clamp(index, 0, cursors.Length - 1);
        MouseCursorSettings.CursorEntry entry = cursors[clampedIndex];
        if (entry == null || entry.Texture == null)
        {
            ResetCursor();
            return;
        }

        Texture2D texture = entry.Texture;
        Vector2 normalizedHotSpot = ClampHotSpot(entry.HotSpot);

        if (_settings.UseSoftwareCursor)
        {
            ApplySoftwareCursor(entry, normalizedHotSpot);
        }
        else
        {
            Vector2 hotSpot = new Vector2(
                normalizedHotSpot.x * texture.width,
                normalizedHotSpot.y * texture.height
            );

            Cursor.visible = true;
            Cursor.SetCursor(texture, hotSpot, CursorMode.Auto);
            SetSoftwareCursorVisible(false);
        }

        _currentIndex = clampedIndex;
        _appliedTexture = entry.Texture;
        _appliedHotSpot = entry.HotSpot;
        _appliedDisplaySize = entry.DisplaySize;
    }

    public void SelectNextCursor()
    {
        if (_settings == null || _settings.Cursors == null || _settings.Cursors.Length == 0)
        {
            ResetCursor();
            return;
        }

        int nextIndex = _currentIndex + 1;
        if (nextIndex >= _settings.Cursors.Length)
        {
            nextIndex = 0;
        }

        SetCursor(nextIndex);
    }

    public void ResetCursor()
    {
        Cursor.visible = true;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        SetSoftwareCursorVisible(false);
        _currentIndex = -1;
        _appliedTexture = null;
        _appliedHotSpot = Vector2.zero;
        _appliedDisplaySize = Vector2.zero;
    }

    private void ApplyDefaultCursor()
    {
        if (_settings == null || !_settings.UseCustomCursor)
        {
            ResetCursor();
            return;
        }

        SetCursor(_settings.DefaultIndex);
    }

    private void ApplySoftwareCursor(MouseCursorSettings.CursorEntry entry, Vector2 normalizedHotSpot)
    {
        EnsureSoftwareCursor();

        Texture2D texture = entry.Texture;
        Vector2 size = entry.DisplaySize;
        if (size.x <= 0f || size.y <= 0f)
        {
            size = new Vector2(texture.width, texture.height);
        }

        HideSystemCursor();

        _softwareCursorImage.texture = texture;
        _softwareCursorImage.uvRect = new Rect(0f, 0f, 1f, 1f);
        _softwareCursorImage.raycastTarget = false;
        _softwareCursorImage.material = null;
        _softwareCursorRect.pivot = new Vector2(normalizedHotSpot.x, 1f - normalizedHotSpot.y);
        _softwareCursorRect.sizeDelta = size;
        _softwareCursorRect.localScale = Vector3.one;

        SetSoftwareCursorVisible(true);
        UpdateSoftwareCursorPosition();
    }

    private void EnsureSoftwareCursor()
    {
        if (_softwareCursorCanvas != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject("SoftwareMouseCursorCanvas");
        canvasObject.transform.SetParent(transform, false);

        _softwareCursorCanvas = canvasObject.AddComponent<Canvas>();
        _softwareCursorCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _softwareCursorCanvas.overrideSorting = true;
        _softwareCursorCanvas.sortingOrder = CursorSortingOrder;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        canvasObject.AddComponent<GraphicRaycaster>().enabled = false;

        GameObject cursorObject = new GameObject("SoftwareMouseCursor");
        cursorObject.transform.SetParent(canvasObject.transform, false);

        _softwareCursorRect = cursorObject.AddComponent<RectTransform>();

        GameObject imageObject = new GameObject("CursorImage");
        imageObject.transform.SetParent(cursorObject.transform, false);
        RectTransform imageRect = imageObject.AddComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        _softwareCursorImage = imageObject.AddComponent<RawImage>();
        _softwareCursorImage.raycastTarget = false;
    }

    private void UpdateSoftwareCursorPosition()
    {
        if (_softwareCursorRect == null || !_softwareCursorRect.gameObject.activeSelf)
        {
            return;
        }

        _softwareCursorRect.position = Input.mousePosition;
    }

    private void UpdateClickReaction()
    {
        if (_softwareCursorRect == null || !_softwareCursorRect.gameObject.activeSelf)
        {
            return;
        }

        float targetScale = Input.GetMouseButton(0) ? _pressedScale : 1f;
        Vector3 target = Vector3.one * targetScale;
        _softwareCursorRect.localScale = Vector3.Lerp(
            _softwareCursorRect.localScale,
            target,
            _pressRecoverSpeed * Time.unscaledDeltaTime
        );
    }

    private void SetSoftwareCursorVisible(bool visible)
    {
        if (_softwareCursorRect != null)
        {
            _softwareCursorRect.gameObject.SetActive(visible);
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus
            && _currentIndex >= 0
            && _settings != null
            && _settings.UseCustomCursor
            && _settings.UseSoftwareCursor)
        {
            HideSystemCursor();
        }
    }

    private static void HideSystemCursor()
    {
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        Cursor.visible = false;
    }

    private static Vector2 ClampHotSpot(Vector2 hotSpot)
    {
        return new Vector2(Mathf.Clamp01(hotSpot.x), Mathf.Clamp01(hotSpot.y));
    }

    private void RefreshCurrentCursorIfNeeded()
    {
        if (_currentIndex < 0 || _settings == null || _settings.Cursors == null)
        {
            return;
        }

        if (_currentIndex >= _settings.Cursors.Length)
        {
            ResetCursor();
            return;
        }

        MouseCursorSettings.CursorEntry entry = _settings.Cursors[_currentIndex];
        if (entry == null)
        {
            ResetCursor();
            return;
        }

        if (_appliedTexture != entry.Texture
            || _appliedHotSpot != entry.HotSpot
            || _appliedDisplaySize != entry.DisplaySize)
        {
            SetCursor(_currentIndex);
        }
    }
}
