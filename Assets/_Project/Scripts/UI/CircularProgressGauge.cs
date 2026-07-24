using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class CircularProgressGauge : MonoBehaviour
{
    private const float ReferenceSize = 100f;
    private const int TextureSize = 128;
    private const int GameplayOverlaySortingOrder = (int)CanvasLayer.Inventory - 1;
    private const float MinimumScreenDiameter = 28f;

    [SerializeField] private CircularProgressGaugeStyle _defaultStyle = new CircularProgressGaugeStyle();
    [SerializeField] private bool _destroyOnHide = true;
    [SerializeField, Min(0f)] private float _fadeOutDuration = 0.12f;
    [SerializeField, Min(0f)] private float _completePopScale = 0.18f;
    [SerializeField, Min(0f)] private float _impactPopScale = 0.28f;
    [SerializeField, Min(0.01f)] private float _impactPopDuration = 0.16f;

    private static Sprite _ringSprite;

    private Transform _target;
    private Camera _mainCamera;
    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private RectTransform _rectTransform;
    private RectTransform _screenRoot;
    private RectTransform _visualRoot;
    private Image _outlineImage;
    private Image _backgroundImage;
    private Image _progressImage;
    private CircularProgressGaugeStyle _style;
    private Coroutine _hideCoroutine;
    private Coroutine _impactCoroutine;
    private float _progress;
    private float _impactScaleOffset;

    public static CircularProgressGauge Create(
        Transform target,
        CircularProgressGaugeStyle style = null,
        CircularProgressGauge prefab = null)
    {
        if (target == null)
        {
            return null;
        }

        CircularProgressGauge gauge = prefab != null
            ? Instantiate(prefab)
            : new GameObject(nameof(CircularProgressGauge)).AddComponent<CircularProgressGauge>();

        gauge.Show(target, style);
        return gauge;
    }

    public void Show(Transform target, CircularProgressGaugeStyle style = null)
    {
        EnsureVisuals();
        StopRunningAnimations();

        _target = target;
        _style = style ?? _defaultStyle ?? new CircularProgressGaugeStyle();
        _mainCamera = Camera.main;
        if (_canvas != null)
        {
            _canvas.worldCamera = null;
        }

        gameObject.SetActive(true);
        _canvasGroup.alpha = 1f;
        _visualRoot.localScale = Vector3.one;
        _outlineImage.color = _style.OutlineColor;
        _backgroundImage.color = _style.BackgroundColor;
        _progressImage.color = _style.ProgressColor;
        SetProgress(0f);
        UpdatePose();
    }

    public void SetRemaining(float remainingSeconds, float durationSeconds)
    {
        if (durationSeconds <= 0f)
        {
            SetProgress(1f);
            return;
        }

        SetProgress(1f - Mathf.Clamp01(remainingSeconds / durationSeconds));
    }

    public void SetProgress(float normalizedProgress)
    {
        EnsureVisuals();

        _progress = Mathf.Clamp01(normalizedProgress);
        _progressImage.fillAmount = _progress;

        CircularProgressGaugeStyle style = _style ?? _defaultStyle;
        if (style == null)
        {
            return;
        }

        float warningT = Mathf.InverseLerp(style.WarningThreshold, 1f, _progress);
        _progressImage.color = Color.Lerp(style.ProgressColor, style.WarningColor, warningT);
    }

    public void Complete()
    {
        SetProgress(1f);
        Hide(true);
    }

    public void Cancel()
    {
        Hide(false);
    }

    public void PlayImpact()
    {
        EnsureVisuals();

        if (_impactCoroutine != null)
        {
            StopCoroutine(_impactCoroutine);
        }

        _impactCoroutine = StartCoroutine(ImpactRoutine());
    }

    public void HideImmediate()
    {
        StopRunningAnimations();

        if (_destroyOnHide)
        {
            Destroy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void Awake()
    {
        EnsureVisuals();
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            HideImmediate();
            return;
        }

        UpdatePose();
        UpdatePulse();
    }

    private void Hide(bool completed)
    {
        if (_hideCoroutine != null)
        {
            StopCoroutine(_hideCoroutine);
        }

        _hideCoroutine = StartCoroutine(HideRoutine(completed));
    }

    private void StopRunningAnimations()
    {
        if (_hideCoroutine != null)
        {
            StopCoroutine(_hideCoroutine);
            _hideCoroutine = null;
        }

        if (_impactCoroutine != null)
        {
            StopCoroutine(_impactCoroutine);
            _impactCoroutine = null;
        }

        _impactScaleOffset = 0f;
    }

    private IEnumerator HideRoutine(bool completed)
    {
        EnsureVisuals();

        float duration = Mathf.Max(0.01f, _fadeOutDuration);
        float elapsed = 0f;
        Vector3 startScale = _visualRoot.localScale;
        Vector3 endScale = completed
            ? Vector3.one * (1f + _completePopScale)
            : Vector3.one * 0.85f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _canvasGroup.alpha = 1f - t;
            _visualRoot.localScale = Vector3.Lerp(startScale, endScale, t);
            yield return null;
        }

        _hideCoroutine = null;
        HideImmediate();
    }

    private IEnumerator ImpactRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _impactPopDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _impactPopDuration);
            _impactScaleOffset = Mathf.Sin(t * Mathf.PI) * _impactPopScale;
            yield return null;
        }

        _impactScaleOffset = 0f;
        _impactCoroutine = null;
    }

    private void UpdatePose()
    {
        if (_target == null)
        {
            return;
        }

        CircularProgressGaugeStyle style = _style ?? _defaultStyle;
        Vector3 offset = style != null ? style.WorldOffset : Vector3.up;
        Vector2 screenOffset = style != null ? style.ScreenOffsetPixels : Vector2.zero;
        float diameter = style != null ? style.WorldDiameter : 0.95f;

        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
        }

        if (_mainCamera != null)
        {
            Vector3 anchorPosition = _target.position + offset;
            Vector3 screenPosition = _mainCamera.WorldToScreenPoint(anchorPosition);
            if (screenPosition.z > 0f)
            {
                screenPosition.x += screenOffset.x;
                screenPosition.y += screenOffset.y;
                _screenRoot.position = screenPosition;
                SetScreenDiameter(anchorPosition, diameter);
            }
            else
            {
                _screenRoot.position = new Vector3(-ReferenceSize, -ReferenceSize, 0f);
            }
        }
        else
        {
            _screenRoot.position = _target.position + offset;
        }

        _screenRoot.localScale = Vector3.one;
    }

    private void SetScreenDiameter(Vector3 anchorPosition, float worldDiameter)
    {
        if (_screenRoot == null || _mainCamera == null)
        {
            return;
        }

        Vector3 halfWidth = _mainCamera.transform.right * (worldDiameter * 0.5f);
        Vector3 left = _mainCamera.WorldToScreenPoint(anchorPosition - halfWidth);
        Vector3 right = _mainCamera.WorldToScreenPoint(anchorPosition + halfWidth);
        float screenDiameter = Mathf.Max(
            MinimumScreenDiameter,
            Vector2.Distance(left, right)
        );

        _screenRoot.sizeDelta = new Vector2(screenDiameter, screenDiameter);
    }

    private void UpdatePulse()
    {
        CircularProgressGaugeStyle style = _style ?? _defaultStyle;
        float scale = 1f + _impactScaleOffset;
        if (style == null || !style.PulseNearComplete || _progress < style.PulseThreshold)
        {
            _visualRoot.localScale = Vector3.one * scale;
            return;
        }

        float pulse = 1f + Mathf.Sin(Time.time * 18f) * style.PulseScale + _impactScaleOffset;
        _visualRoot.localScale = Vector3.one * pulse;
    }

    private void EnsureVisuals()
    {
        if (_canvasGroup != null
            && _visualRoot != null
            && _screenRoot != null
            && _outlineImage != null
            && _backgroundImage != null
            && _progressImage != null)
        {
            return;
        }

        _rectTransform = gameObject.GetComponent<RectTransform>();
        if (_rectTransform == null)
        {
            _rectTransform = gameObject.AddComponent<RectTransform>();
        }

        _canvas = gameObject.GetComponent<Canvas>();
        if (_canvas == null)
        {
            _canvas = gameObject.AddComponent<Canvas>();
        }
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.overrideSorting = true;
        _canvas.sortingOrder = GameplayOverlaySortingOrder;

        _canvasGroup = gameObject.GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        _rectTransform.sizeDelta = new Vector2(ReferenceSize, ReferenceSize);

        if (_screenRoot != null)
        {
            Destroy(_screenRoot.gameObject);
        }

        _screenRoot = CreateScreenRoot(transform);
        _visualRoot = CreateVisualRoot(_screenRoot);

        _outlineImage = CreateRingImage("OutlineRing", _visualRoot, 16f);
        _outlineImage.fillAmount = 1f;

        _backgroundImage = CreateRingImage("BackgroundRing", _visualRoot, 2f);
        _backgroundImage.fillAmount = 1f;

        _progressImage = CreateRingImage("ProgressRing", _visualRoot, 2f);
        _progressImage.fillAmount = 0f;
        _progressImage.type = Image.Type.Filled;
        _progressImage.fillMethod = Image.FillMethod.Radial360;
        _progressImage.fillOrigin = (int)Image.Origin360.Top;
        _progressImage.fillClockwise = true;
    }

    private static RectTransform CreateVisualRoot(Transform parent)
    {
        GameObject child = new GameObject("VisualRoot");
        child.transform.SetParent(parent, false);

        RectTransform rect = child.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        return rect;
    }

    private static RectTransform CreateScreenRoot(Transform parent)
    {
        GameObject child = new GameObject("ScreenRoot");
        child.transform.SetParent(parent, false);

        RectTransform rect = child.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(ReferenceSize, ReferenceSize);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static Image CreateRingImage(string name, Transform parent, float outwardPadding)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);

        RectTransform rect = child.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(-outwardPadding, -outwardPadding);
        rect.offsetMax = new Vector2(outwardPadding, outwardPadding);

        Image image = child.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = GetRingSprite();
        image.type = Image.Type.Simple;
        return image;
    }

    private static Sprite GetRingSprite()
    {
        if (_ringSprite != null)
        {
            return _ringSprite;
        }

        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.name = "GeneratedCircularProgressRing";

        float center = (TextureSize - 1) * 0.5f;
        float outerRadius = TextureSize * 0.48f;
        float innerRadius = TextureSize * 0.27f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float outerAlpha = Mathf.Clamp01(outerRadius - distance + 1f);
                float innerAlpha = Mathf.Clamp01(distance - innerRadius + 1f);
                float alpha = Mathf.Min(outerAlpha, innerAlpha);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        _ringSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, TextureSize, TextureSize),
            new Vector2(0.5f, 0.5f),
            ReferenceSize
        );

        return _ringSprite;
    }
}
