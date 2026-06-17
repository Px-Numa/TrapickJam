using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MessageRuntimeView : MonoBehaviour
{
    // 現段階では正式Prefabではなく、動作確認用の仮UIを実行時に生成している。
    // 本番UIが決まったら、このクラスをPrefab参照方式へ差し替える想定。
    private GameObject _conversationPanel;
    private GameObject _conversationImageFrame;
    private RawImage _conversationImage;
    private TextMeshProUGUI _conversationSpeaker;
    private TextMeshProUGUI _conversationBody;
    private GameObject _hintPanel;
    private GameObject _hintImageFrame;
    private RawImage _hintImage;
    private TextMeshProUGUI _hintBody;

    private void Awake()
    {
        BuildTemporaryUi();
        HideConversation();
        HideHint();
    }

    public void ShowConversation(string speaker, string text, int visibleCharacters, Texture characterImage)
    {
        _conversationPanel.SetActive(true);
        SetImage(_conversationImageFrame, _conversationImage, characterImage);
        _conversationSpeaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(speaker));
        _conversationSpeaker.text = speaker;
        SetText(_conversationBody, text, visibleCharacters);
    }

    public void HideConversation()
    {
        if (_conversationPanel != null)
        {
            _conversationPanel.SetActive(false);
        }
    }

    public void ShowHint(string text, int visibleCharacters, Texture characterImage)
    {
        _hintPanel.SetActive(true);
        SetImage(_hintImageFrame, _hintImage, characterImage);
        SetText(_hintBody, text, visibleCharacters);
    }

    public void HideHint()
    {
        if (_hintPanel != null)
        {
            _hintPanel.SetActive(false);
        }
    }

    private static void SetText(TMP_Text target, string text, int visibleCharacters)
    {
        target.text = text ?? string.Empty;
        target.maxVisibleCharacters = visibleCharacters;
    }

    private static void SetImage(GameObject frame, RawImage image, Texture texture)
    {
        bool hasImage = texture != null;
        frame.SetActive(hasImage);
        image.texture = texture;

        AspectRatioFitter fitter = image.GetComponent<AspectRatioFitter>();

        if (hasImage && fitter != null)
        {
            // 縦横比を保ったまま、仮の画像枠内に収める。
            fitter.aspectRatio = (float)texture.width / texture.height;
        }
    }

    private void BuildTemporaryUi()
    {
        GameObject canvasObject = new("MessageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
        scaler.matchWidthOrHeight = 0.5f;

        _conversationPanel = CreatePanel(
            "ConversationPanel",
            canvasObject.transform,
            new Vector2(0.08f, 0.05f),
            new Vector2(0.92f, 0.30f),
            new Color(0.04f, 0.05f, 0.08f, 0.90f)
        );
        // 会話・強制イベントでは、キャラクター画像をテキストボックス左側に置く。
        _conversationImageFrame = CreatePanel(
            "CharacterImageFrame",
            _conversationPanel.transform,
            new Vector2(0.035f, 0.12f),
            new Vector2(0.20f, 0.88f),
            new Color(0.0f, 0.0f, 0.0f, 0.35f)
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
            30.0f,
            FontStyles.Bold
        );
        _conversationBody = CreateText(
            "Body",
            _conversationPanel.transform,
            new Vector2(0.23f, 0.12f),
            new Vector2(0.96f, 0.70f),
            34.0f,
            FontStyles.Normal
        );

        _hintPanel = CreatePanel(
            "HintPanel",
            canvasObject.transform,
            new Vector2(0.68f, 0.78f),
            new Vector2(0.96f, 0.95f),
            new Color(0.04f, 0.05f, 0.08f, 0.82f)
        );
        // ヒントでは、本文を左に残してキャラクター画像を右側に置く。
        _hintImageFrame = CreatePanel(
            "CharacterImageFrame",
            _hintPanel.transform,
            new Vector2(0.73f, 0.14f),
            new Vector2(0.94f, 0.86f),
            new Color(0.0f, 0.0f, 0.0f, 0.35f)
        );
        _hintImage = CreateRawImage(
            "CharacterImage",
            _hintImageFrame.transform,
            new Vector2(0.06f, 0.06f),
            new Vector2(0.94f, 0.94f)
        );
        _hintBody = CreateText(
            "Body",
            _hintPanel.transform,
            new Vector2(0.06f, 0.12f),
            new Vector2(0.70f, 0.88f),
            26.0f,
            FontStyles.Normal
        );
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
        fitter.aspectRatio = 1.0f;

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
