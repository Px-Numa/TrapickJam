using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider))]
public sealed class KingSlimeBossBattleTrigger : MonoBehaviour
{
    [SerializeField] private EnemyController _boss;
    [SerializeField] private AudioClip _bossBgm;
    [SerializeField] private TMP_FontAsset _titleFont;
    [SerializeField] private TopDownCameraController _cameraController;
    [SerializeField, Min(1f)] private float _introCameraDistance = 9f;
    [SerializeField, Min(0f)] private float _introCameraHeight = 3.5f;
    [SerializeField, Min(0f)] private float _introLookHeight = 3f;
    [SerializeField, Min(0f)] private float _cameraArrivalTimeout = 2f;
    [SerializeField, Min(0f)] private float _bgmFadeOutDuration = 0.8f;
    [SerializeField, Min(0f)] private float _bossBgmFadeInDuration = 0.6f;
    [SerializeField, Min(0f)] private float _titleEnterDuration = 0.65f;
    [SerializeField, Min(0f)] private float _titleHoldDuration = 2f;
    [SerializeField, Min(0f)] private float _titleExitDuration = 0.45f;

    private BoxCollider _trigger;
    private bool _hasStarted;
    private Coroutine _introCoroutine;
    private IDisposable _gameplayLockToken;
    private GameObject _introCanvas;

    private void Awake()
    {
        _trigger = GetComponent<BoxCollider>();
        _trigger.isTrigger = true;
        ResolveCamera();
        SubscribeToBoss();
    }

    public void Configure(
        EnemyController boss,
        AudioClip bossBgm,
        TMP_FontAsset titleFont,
        Bounds areaBounds)
    {
        UnsubscribeFromBoss();
        _boss = boss;
        _bossBgm = bossBgm;
        _titleFont = titleFont;
        SubscribeToBoss();
        ResolveCamera();

        transform.position = areaBounds.center;
        _trigger.center = Vector3.zero;
        _trigger.size = new Vector3(
            Mathf.Max(4f, areaBounds.size.x),
            Mathf.Max(4f, areaBounds.size.y),
            Mathf.Max(4f, areaBounds.size.z)
        );
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_hasStarted || !IsPlayerBody(other))
        {
            return;
        }

        _hasStarted = true;
        _trigger.enabled = false;
        _introCoroutine = StartCoroutine(
            PlayIntroAsync(other.transform)
        );
    }

    private IEnumerator PlayIntroAsync(Transform player)
    {
        _gameplayLockToken = GameplayLock.Acquire();

        if (_boss != null && player != null)
        {
            _boss.FaceVisualTowardImmediate(
                player.position - _boss.transform.position
            );
        }

        if (_cameraController != null && _boss != null)
        {
            _cameraController.FocusCinematicTarget(
                _boss.VisualRoot,
                player,
                _introCameraDistance,
                _introCameraHeight,
                _introLookHeight
            );
            yield return WaitForCameraAsync();
        }

        BGMManager bgmManager = BGMManager.Instance;
        if (bgmManager != null)
        {
            yield return bgmManager.FadeOutAsync(
                _bgmFadeOutDuration
            );
        }

        if (bgmManager != null && _bossBgm != null)
        {
            StartCoroutine(bgmManager.FadeInAsync(
                _bossBgm,
                _bossBgmFadeInDuration
            ));
        }

        yield return PlayTitleAsync();

        if (_cameraController != null)
        {
            _cameraController.ReturnToFollowTarget();
            yield return WaitForCameraAsync();
        }

        _boss?.SetCombatEnabled(true);
        ReleaseGameplayLock();
        _introCoroutine = null;
    }

    private IEnumerator PlayTitleAsync()
    {
        CanvasGroup group;
        RectTransform title;
        CreateTitleView(out group, out title);

        const float referenceWidth = 1920f;
        const float titleY = -120f;
        Vector2 start = new Vector2(
            referenceWidth * 0.75f,
            titleY
        );
        Vector2 center = new Vector2(0f, titleY);

        yield return AnimateTitleAsync(
            title,
            group,
            start,
            center,
            0f,
            1f,
            _titleEnterDuration
        );

        if (_titleHoldDuration > 0f)
        {
            yield return new WaitForSeconds(
                _titleHoldDuration
            );
        }

        yield return AnimateTitleAsync(
            title,
            group,
            center,
            new Vector2(
                -referenceWidth * 0.55f,
                center.y
            ),
            1f,
            0f,
            _titleExitDuration
        );

        DestroyTitleView();
    }

    private void CreateTitleView(
        out CanvasGroup group,
        out RectTransform title)
    {
        _introCanvas = new GameObject(
            "KingSlimeBossIntro",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup)
        );

        Canvas canvas = _introCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = (int)CanvasLayer.PauseDisplay - 1;

        CanvasScaler scaler = _introCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        group = _introCanvas.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        Image backdrop = CreateSolidImage(
            "Backdrop",
            _introCanvas.transform,
            new Color(0.015f, 0.02f, 0.025f, 0.38f)
        );
        SetStretch(backdrop.rectTransform);

        Image topBar = CreateSolidImage(
            "TopCinematicBar",
            _introCanvas.transform,
            new Color(0.005f, 0.008f, 0.01f, 0.98f)
        );
        RectTransform topBarRect = topBar.rectTransform;
        topBarRect.anchorMin = new Vector2(0f, 1f);
        topBarRect.anchorMax = new Vector2(1f, 1f);
        topBarRect.pivot = new Vector2(0.5f, 1f);
        topBarRect.sizeDelta = new Vector2(0f, 92f);
        topBarRect.anchoredPosition = Vector2.zero;

        Image bottomBar = CreateSolidImage(
            "BottomCinematicBar",
            _introCanvas.transform,
            new Color(0.005f, 0.008f, 0.01f, 0.98f)
        );
        RectTransform bottomBarRect = bottomBar.rectTransform;
        bottomBarRect.anchorMin = Vector2.zero;
        bottomBarRect.anchorMax = new Vector2(1f, 0f);
        bottomBarRect.pivot = new Vector2(0.5f, 0f);
        bottomBarRect.sizeDelta = new Vector2(0f, 92f);
        bottomBarRect.anchoredPosition = Vector2.zero;

        Image nameBand = CreateSolidImage(
            "NameBand",
            _introCanvas.transform,
            new Color(0.02f, 0.035f, 0.04f, 0.72f)
        );
        RectTransform nameBandRect = nameBand.rectTransform;
        nameBandRect.anchorMin = new Vector2(0f, 0.5f);
        nameBandRect.anchorMax = new Vector2(1f, 0.5f);
        nameBandRect.pivot = new Vector2(0.5f, 0.5f);
        nameBandRect.sizeDelta = new Vector2(0f, 270f);
        nameBandRect.anchoredPosition = new Vector2(0f, -120f);

        GameObject titleObject = new GameObject(
            "BossTitleGroup",
            typeof(RectTransform)
        );
        titleObject.transform.SetParent(_introCanvas.transform, false);

        title = titleObject.GetComponent<RectTransform>();
        title.anchorMin = new Vector2(0.5f, 0.5f);
        title.anchorMax = new Vector2(0.5f, 0.5f);
        title.pivot = new Vector2(0.5f, 0.5f);
        title.sizeDelta = new Vector2(1260f, 250f);

        Image goldLine = CreateSolidImage(
            "GoldAccent",
            title,
            new Color(1f, 0.72f, 0.22f, 1f)
        );
        RectTransform goldLineRect = goldLine.rectTransform;
        goldLineRect.anchorMin = new Vector2(0.5f, 0.5f);
        goldLineRect.anchorMax = new Vector2(0.5f, 0.5f);
        goldLineRect.sizeDelta = new Vector2(760f, 5f);
        goldLineRect.anchoredPosition = new Vector2(0f, 64f);

        Image cyanLine = CreateSolidImage(
            "CyanAccent",
            title,
            new Color(0.2f, 0.94f, 1f, 0.9f)
        );
        RectTransform cyanLineRect = cyanLine.rectTransform;
        cyanLineRect.anchorMin = new Vector2(0.5f, 0.5f);
        cyanLineRect.anchorMax = new Vector2(0.5f, 0.5f);
        cyanLineRect.sizeDelta = new Vector2(360f, 3f);
        cyanLineRect.anchoredPosition = new Vector2(0f, -78f);

        CreateTitleText(
            "BattleLabel",
            title,
            "最終決戦",
            38f,
            new Color(1f, 0.78f, 0.34f, 1f),
            FontStyles.Bold,
            new Vector2(0f, 94f),
            new Vector2(700f, 58f)
        );
        TextMeshProUGUI bossName = CreateTitleText(
            "BossName",
            title,
            "スライムキング",
            80f,
            Color.white,
            FontStyles.Bold,
            new Vector2(0f, 3f),
            new Vector2(1180f, 115f)
        );
        bossName.outlineColor = new Color32(10, 25, 30, 255);
        bossName.outlineWidth = 0.24f;
        CreateTitleText(
            "BossSubtitle",
            title,
            "コンボをつなぎ 王の守りを打ち破れ",
            30f,
            new Color(0.55f, 0.95f, 1f, 1f),
            FontStyles.Bold,
            new Vector2(0f, -103f),
            new Vector2(1100f, 54f)
        );
    }

    private TextMeshProUGUI CreateTitleText(
        string objectName,
        Transform parent,
        string content,
        float fontSize,
        Color color,
        FontStyles style,
        Vector2 position,
        Vector2 size)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );
        textObject.transform.SetParent(parent, false);

        RectTransform rect =
            textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        TextMeshProUGUI text =
            textObject.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        if (_titleFont != null)
        {
            text.font = _titleFont;
        }

        return text;
    }

    private static Image CreateSolidImage(
        string objectName,
        Transform parent,
        Color color)
    {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void SetStretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static IEnumerator AnimateTitleAsync(
        RectTransform title,
        CanvasGroup group,
        Vector2 from,
        Vector2 to,
        float fromAlpha,
        float toAlpha,
        float duration)
    {
        if (duration <= 0f)
        {
            title.anchoredPosition = to;
            title.localScale = Vector3.one;
            group.alpha = toAlpha;
            yield break;
        }

        float fromScale = fromAlpha < toAlpha ? 0.9f : 1f;
        float toScale = fromAlpha < toAlpha ? 1f : 1.04f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / duration)
            );
            title.anchoredPosition = Vector2.LerpUnclamped(
                from,
                to,
                t
            );
            title.localScale = Vector3.one * Mathf.Lerp(
                fromScale,
                toScale,
                t
            );
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            yield return null;
        }

        title.anchoredPosition = to;
        title.localScale = Vector3.one * toScale;
        group.alpha = toAlpha;
    }

    private IEnumerator WaitForCameraAsync()
    {
        float elapsed = 0f;
        while (_cameraController != null &&
            !_cameraController.IsNearDesiredView() &&
            elapsed < _cameraArrivalTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void HandleBossDied()
    {
        if (_introCoroutine != null)
        {
            StopCoroutine(_introCoroutine);
            _introCoroutine = null;
        }

        DestroyTitleView();
        ReleaseGameplayLock();
        _cameraController?.ReturnToFollowTarget();
    }

    private void ResolveCamera()
    {
        if (_cameraController == null && Camera.main != null)
        {
            _cameraController =
                Camera.main.GetComponent<TopDownCameraController>();
        }
    }

    private void SubscribeToBoss()
    {
        if (_boss != null)
        {
            _boss.OnDied -= HandleBossDied;
            _boss.OnDied += HandleBossDied;
        }
    }

    private void UnsubscribeFromBoss()
    {
        if (_boss != null)
        {
            _boss.OnDied -= HandleBossDied;
        }
    }

    private static bool IsPlayerBody(Collider other)
    {
        return other.GetComponentInParent<PlayerMovement>() != null;
    }

    private void DestroyTitleView()
    {
        if (_introCanvas != null)
        {
            Destroy(_introCanvas);
            _introCanvas = null;
        }
    }

    private void ReleaseGameplayLock()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }

    private void OnDestroy()
    {
        UnsubscribeFromBoss();
        DestroyTitleView();
        ReleaseGameplayLock();
    }
}
