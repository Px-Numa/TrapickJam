using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MessageRuntimeView : MonoBehaviour
{
    private static readonly Vector2 ReferenceResolution = new(1920f, 1080f);
    private static readonly Vector2 ConversationAnchorMin = new(0.08f, 0.05f);
    private static readonly Vector2 ConversationAnchorMax = new(0.92f, 0.30f);
    // ヒントのレイアウト既定値。Resources の IhoneHintSettings が見つからない場合の
    // フォールバックとして使う。通常は設定アセット側の値で上書きされる。
    private static readonly Vector2 HintAnchorMin = new(0.48f, 0.77f);
    private static readonly Vector2 HintAnchorMax = new(0.78f, 0.94f);
    private static readonly Vector2 HintSpeakerAnchorMin = new(0.28f, 0.67f);
    private static readonly Vector2 HintSpeakerAnchorMax = new(0.76f, 0.90f);
    private static readonly Vector2 HintBodyAnchorMin = new(0.28f, 0.13f);
    private static readonly Vector2 HintBodyAnchorMax = new(0.76f, 0.77f);
    private const float HintSpeakerFontSize = 23f;
    private const float HintBodyFontSizeMin = 18f;
    private const float HintBodyFontSizeMax = 25f;
    private const float IhoneConversationWidthScale = 1.12f;
    private const float HintCharacterWidthScale = 1.30f;

    private GameObject _conversationPanel;
    private GameObject _conversationImageFrame;
    private RawImage _conversationImage;
    private TextMeshProUGUI _conversationSpeaker;
    private TextMeshProUGUI _conversationBody;
    private TextMeshProUGUI _conversationAdvanceIndicator;
    private RectTransform _conversationRect;
    private Coroutine _conversationEmphasisRoutine;
    private MessagePageLayout _conversationLayout = (MessagePageLayout)(-1);
    private GameObject _hintPanel;
    private RectTransform _hintPanelRect;
    private GameObject _hintImageFrame;
    private RawImage _hintImage;
    private TextMeshProUGUI _hintSpeaker;
    private TextMeshProUGUI _hintBody;
    private Button _hintRetryButton;
    private TextMeshProUGUI _hintRetryLabel;
    private Button _hintNextButton;
    private TextMeshProUGUI _hintNextLabel;

    public event Action HintRetryRequested;
    public event Action HintNextRequested;

    public RectTransform HintRoot => _hintPanelRect;

    private void Awake()
    {
        BuildUi();
        HideConversation();
        HideHint();
    }

    public void ShowConversation(
        string speaker,
        string text,
        int visibleCharacters,
        Texture characterImage,
        MessagePageLayout layout)
    {
        _conversationPanel.SetActive(true);
        ApplyConversationLayout(layout);
        SetImage(
            _conversationImageFrame,
            _conversationImage,
            layout == MessagePageLayout.FullWidth ? null : characterImage,
            string.Equals(speaker, "IHone", StringComparison.OrdinalIgnoreCase)
                ? IhoneConversationWidthScale
                : 1f);
        _conversationSpeaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(speaker));
        _conversationSpeaker.text = speaker;
        SetText(_conversationBody, text, visibleCharacters);
        SetConversationAdvanceIndicatorVisible(visibleCharacters >= GetTextLength(text));
    }

    private void ApplyConversationLayout(MessagePageLayout layout)
    {
        if (_conversationLayout == layout)
        {
            return;
        }

        _conversationLayout = layout;
        bool fullWidth = layout == MessagePageLayout.FullWidth;
        SetAnchors(
            _conversationSpeaker.rectTransform,
            fullWidth ? new Vector2(0.045f, 0.70f) : new Vector2(0.23f, 0.70f),
            new Vector2(0.96f, 0.94f));
        SetAnchors(
            _conversationBody.rectTransform,
            fullWidth ? new Vector2(0.045f, 0.12f) : new Vector2(0.23f, 0.12f),
            fullWidth ? new Vector2(0.94f, 0.88f) : new Vector2(0.91f, 0.70f));

        _conversationBody.alignment = fullWidth
            ? TextAlignmentOptions.Center
            : TextAlignmentOptions.TopLeft;
    }

    public void PlayConversationEmphasis(MessageEmphasis emphasis)
    {
        if (_conversationRect == null || emphasis == MessageEmphasis.None)
        {
            return;
        }

        if (_conversationEmphasisRoutine != null)
        {
            StopCoroutine(_conversationEmphasisRoutine);
        }

        _conversationEmphasisRoutine = StartCoroutine(ConversationEmphasisRoutine(emphasis));
    }

    public void HideConversation()
    {
        if (_conversationPanel != null)
        {
            _conversationPanel.SetActive(false);
        }

        SetConversationAdvanceIndicatorVisible(false);

        if (_conversationEmphasisRoutine != null)
        {
            StopCoroutine(_conversationEmphasisRoutine);
            _conversationEmphasisRoutine = null;
        }

        if (_conversationRect != null)
        {
            _conversationRect.anchoredPosition = Vector2.zero;
        }
    }

    private System.Collections.IEnumerator ConversationEmphasisRoutine(MessageEmphasis emphasis)
    {
        float duration = emphasis switch
        {
            MessageEmphasis.ImpactShake => 0.58f,
            MessageEmphasis.BigShake => 0.34f,
            _ => 0.22f
        };
        float strength = emphasis switch
        {
            MessageEmphasis.ImpactShake => 42f,
            MessageEmphasis.BigShake => 18f,
            _ => 8f
        };
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float fade = 1f - Mathf.Clamp01(elapsed / duration);
            _conversationRect.anchoredPosition = UnityEngine.Random.insideUnitCircle * strength * fade;
            yield return null;
        }

        _conversationRect.anchoredPosition = Vector2.zero;
        _conversationEmphasisRoutine = null;
    }

    public void ShowHint(string speaker, string text, int visibleCharacters, Texture characterImage)
    {
        // 非表示から表示に切り替わる瞬間だけ設定を読み直す。
        // 表示中は毎フレームこのメソッドが呼ばれるため、そこで毎回適用すると無駄になる。
        // この作りのおかげで、再生中に IhoneHintSettings を編集すると次の表示から反映される。
        if (!_hintPanel.activeSelf)
        {
            ApplyHintLayout();
        }

        _hintPanel.SetActive(true);
        SetImage(_hintImageFrame, _hintImage, characterImage, HintCharacterWidthScale);
        _hintSpeaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(speaker));
        _hintSpeaker.text = speaker;
        SetText(_hintBody, text, visibleCharacters);
    }

    public void ShowHint(string text, int visibleCharacters, Texture characterImage)
    {
        ShowHint(string.Empty, text, visibleCharacters, characterImage);
    }

    public void HideHint()
    {
        if (_hintPanel != null)
        {
            _hintPanel.SetActive(false);
        }
    }

    public void SetHintRetryVisible(bool visible, string label = "やり直す")
    {
        if (_hintRetryButton == null)
        {
            return;
        }

        _hintRetryButton.gameObject.SetActive(visible);
        _hintRetryLabel.text = label;
    }

    public void SetHintNextVisible(bool visible, string label = "次へ")
    {
        if (_hintNextButton == null)
        {
            return;
        }

        _hintNextButton.gameObject.SetActive(visible);
        _hintNextLabel.text = label;
    }

    private static void SetText(TMP_Text target, string text, int visibleCharacters)
    {
        target.text = text ?? string.Empty;
        target.maxVisibleCharacters = visibleCharacters;
    }

    private static void SetImage(GameObject frame, RawImage image, Texture texture, float widthScale = 1f)
    {
        bool hasImage = texture != null;
        frame.SetActive(hasImage);
        image.texture = texture;

        AspectRatioFitter fitter = image.GetComponent<AspectRatioFitter>();

        if (hasImage && fitter != null)
        {
            fitter.aspectRatio = (float)texture.width / texture.height * widthScale;
        }
    }

    private void BuildUi()
    {
        GameObject canvasObject = new("MessageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildConversation(canvasObject.transform);
        BuildHint(canvasObject.transform);
    }

    private void BuildConversation(Transform parent)
    {
        _conversationPanel = CreatePanel(
            "ConversationPanel",
            parent,
            ConversationAnchorMin,
            ConversationAnchorMax,
            new Color(0.015f, 0.018f, 0.028f, 0.96f)
        );
        _conversationRect = _conversationPanel.GetComponent<RectTransform>();

        _conversationImageFrame = CreatePanel(
            "CharacterImageFrame",
            _conversationPanel.transform,
            new Vector2(0.035f, 0.12f),
            new Vector2(0.20f, 0.88f),
            new Color(0f, 0f, 0f, 0.35f)
        );
        _conversationImage = CreateRawImage(
            "CharacterImage",
            _conversationImageFrame.transform,
            new Vector2(0.06f, 0.06f),
            new Vector2(0.94f, 0.94f)
        );
        _conversationSpeaker = CreateText(
            "Speaker",
            _conversationPanel.transform,
            new Vector2(0.23f, 0.70f),
            new Vector2(0.96f, 0.94f),
            30f,
            FontStyles.Bold
        );
        _conversationBody = CreateText(
            "Body",
            _conversationPanel.transform,
            new Vector2(0.23f, 0.12f),
            new Vector2(0.91f, 0.70f),
            34f,
            FontStyles.Bold
        );

        _conversationAdvanceIndicator = CreateText(
            "AdvanceIndicator",
            _conversationPanel.transform,
            new Vector2(0.92f, 0.07f),
            new Vector2(0.97f, 0.24f),
            34f,
            FontStyles.Bold
        );
        _conversationAdvanceIndicator.text = "▼";
        _conversationAdvanceIndicator.alignment = TextAlignmentOptions.Center;
        _conversationAdvanceIndicator.color = new Color(1f, 1f, 1f, 0.88f);
        _conversationAdvanceIndicator.gameObject.SetActive(false);
    }

    private void BuildHint(Transform parent)
    {
        _hintPanel = CreatePanel(
            "CharacterHintPanel",
            parent,
            HintAnchorMin,
            HintAnchorMax,
            new Color(0.012f, 0.016f, 0.026f, 0.94f)
        );
        _hintPanelRect = _hintPanel.GetComponent<RectTransform>();

        _hintImageFrame = CreatePanel(
            "CharacterImageFrame",
            _hintPanel.transform,
            new Vector2(0.05f, 0.08f),
            new Vector2(0.23f, 0.92f),
            Color.clear
        );
        _hintImage = CreateRawImage(
            "CharacterImage",
            _hintImageFrame.transform,
            Vector2.zero,
            Vector2.one
        );

        _hintSpeaker = CreateText(
            "Speaker",
            _hintPanel.transform,
            HintSpeakerAnchorMin,
            HintSpeakerAnchorMax,
            HintSpeakerFontSize,
            FontStyles.Bold
        );
        _hintSpeaker.color = new Color(1f, 0.86f, 0.48f);

        _hintBody = CreateText(
            "Body",
            _hintPanel.transform,
            HintBodyAnchorMin,
            HintBodyAnchorMax,
            HintBodyFontSizeMax,
            FontStyles.Bold
        );
        _hintBody.enableAutoSizing = true;
        _hintBody.fontSizeMin = HintBodyFontSizeMin;
        _hintBody.fontSizeMax = HintBodyFontSizeMax;

        _hintRetryButton = CreateHintButton(
            "HintRetryButton",
            new Vector2(0.79f, 0.52f),
            new Vector2(0.95f, 0.78f),
            out _hintRetryLabel);
        _hintRetryButton.onClick.AddListener(() => HintRetryRequested?.Invoke());
        _hintRetryLabel.text = "やり直す";

        _hintNextButton = CreateHintButton(
            "HintNextButton",
            new Vector2(0.79f, 0.18f),
            new Vector2(0.95f, 0.44f),
            out _hintNextLabel);
        _hintNextButton.onClick.AddListener(() => HintNextRequested?.Invoke());
        _hintNextLabel.text = "次へ";

        _hintRetryButton.gameObject.SetActive(false);
        _hintNextButton.gameObject.SetActive(false);

        // 設定アセットがあれば、組み上げた直後にその値で上書きする。
        ApplyHintLayout();
    }

    /// <summary>
    /// IhoneHintSettings のレイアウト設定をヒントUIへ反映する。
    /// 設定アセットが見つからない場合は、コード側の既定値のままにする。
    /// </summary>
    public void ApplyHintLayout()
    {
        IhoneHintSettings settings = IhoneHintSettings.GetOrLoad();

        if (settings == null)
        {
            return;
        }

        // パネルのアンカーを戻すと anchoredPosition もゼロに戻るため、
        // UISlideHider がスライドさせている最中に触らないよう、
        // 呼び出し側では非表示のタイミングに限定している。
        SetAnchors(
            _hintPanelRect,
            settings.PanelAnchorMin,
            settings.PanelAnchorMax
        );

        if (_hintSpeaker != null)
        {
            SetAnchors(
                _hintSpeaker.rectTransform,
                settings.SpeakerAnchorMin,
                settings.SpeakerAnchorMax
            );
            _hintSpeaker.fontSize = settings.SpeakerFontSize;
        }

        if (_hintBody != null)
        {
            SetAnchors(
                _hintBody.rectTransform,
                settings.BodyAnchorMin,
                settings.BodyAnchorMax
            );
            _hintBody.fontSizeMin = settings.BodyFontSizeMin;
            _hintBody.fontSizeMax = settings.BodyFontSizeMax;
        }
    }

    private static void SetAnchors(
        RectTransform rect,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Button CreateHintButton(
        string objectName,
        Vector2 anchorMin,
        Vector2 anchorMax,
        out TextMeshProUGUI label)
    {
        GameObject buttonObject = new(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(_hintPanel.transform, false);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = anchorMin;
        buttonRect.anchorMax = anchorMax;
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0.22f, 0.27f, 0.38f, 0.95f);

        label = CreateText(
            "Label",
            buttonObject.transform,
            Vector2.zero,
            Vector2.one,
            20f,
            FontStyles.Bold
        );
        label.alignment = TextAlignmentOptions.Center;

        return buttonObject.GetComponent<Button>();
    }

    private void SetConversationAdvanceIndicatorVisible(bool visible)
    {
        if (_conversationAdvanceIndicator != null
            && _conversationAdvanceIndicator.gameObject.activeSelf != visible)
        {
            _conversationAdvanceIndicator.gameObject.SetActive(visible);
        }
    }

    private static int GetTextLength(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int count = 0;
        bool insideTag = false;

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<')
            {
                insideTag = true;
            }
            else if (insideTag && text[i] == '>')
            {
                insideTag = false;
            }
            else if (!insideTag)
            {
                count++;
            }
        }

        return count;
    }

    private static GameObject CreatePanel(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Color color)
    {
        GameObject panel = new(objectName, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = panel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        return panel;
    }

    private static RawImage CreateRawImage(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        GameObject imageObject = new(objectName, typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        imageObject.transform.SetParent(parent, false);

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage image = imageObject.GetComponent<RawImage>();
        image.color = Color.white;
        image.raycastTarget = false;

        AspectRatioFitter fitter = imageObject.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 0.5f * HintCharacterWidthScale;

        return image;
    }

    private static TextMeshProUGUI CreateText(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        float fontSize,
        FontStyles fontStyle)
    {
        GameObject textObject = new(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;

        return text;
    }
}
