using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialHintView : MonoBehaviour
{
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _bodyText;
    private TextMeshProUGUI _statusText;
    private Button _resetButton;
    private RawImage _characterImage;

    public event Action ResetRequested;

    private void Awake()
    {
        BuildView();
    }

    public void Show(string title, string body, string status = "")
    {
        _titleText.text = title;
        _bodyText.text = body;
        _statusText.text = status;
        gameObject.SetActive(true);
    }

    public void SetStatus(string status)
    {
        _statusText.text = status;
    }

    public void SetResetButtonVisible(bool visible)
    {
        _resetButton.gameObject.SetActive(visible);
    }

    public void SetCharacterImage(Texture image)
    {
        _characterImage.texture = image;
        _characterImage.gameObject.SetActive(image != null);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void BuildView()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();

        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>() ?? gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        GameObject panelObject = new("TutorialHintPanel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(transform, false);
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.anchorMin = new Vector2(0.56f, 0.58f);
        panel.anchorMax = new Vector2(0.98f, 0.96f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        panelObject.GetComponent<Image>().color = new Color(0.035f, 0.045f, 0.07f, 0.9f);

        GameObject imageFrame = new("IHoneFrame", typeof(RectTransform), typeof(Image));
        imageFrame.transform.SetParent(panel, false);
        SetRect(imageFrame.GetComponent<RectTransform>(), new Vector2(0.74f, 0.16f), new Vector2(0.96f, 0.88f));
        Image frameImage = imageFrame.GetComponent<Image>();
        frameImage.color = new Color(0f, 0f, 0f, 0.35f);
        frameImage.raycastTarget = false;

        GameObject imageObject = new("IHone", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        imageObject.transform.SetParent(imageFrame.transform, false);
        _characterImage = imageObject.GetComponent<RawImage>();
        _characterImage.color = Color.white;
        _characterImage.raycastTarget = false;
        AspectRatioFitter aspectRatio = imageObject.GetComponent<AspectRatioFitter>();
        aspectRatio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspectRatio.aspectRatio = 0.634f;
        SetRect(_characterImage.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));

        _titleText = CreateText(panel, "Title", 34f, FontStyles.Bold);
        SetRect(_titleText.rectTransform, new Vector2(0.04f, 0.76f), new Vector2(0.70f, 0.95f));

        _bodyText = CreateText(panel, "Body", 25f, FontStyles.Normal);
        _bodyText.textWrappingMode = TextWrappingModes.Normal;
        _bodyText.alignment = TextAlignmentOptions.TopLeft;
        SetRect(_bodyText.rectTransform, new Vector2(0.04f, 0.26f), new Vector2(0.70f, 0.75f));

        _statusText = CreateText(panel, "Status", 23f, FontStyles.Bold);
        _statusText.color = new Color(0.35f, 1f, 0.65f);
        SetRect(_statusText.rectTransform, new Vector2(0.04f, 0.07f), new Vector2(0.42f, 0.24f));

        GameObject buttonObject = new("ResetButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(panel, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        SetRect(buttonRect, new Vector2(0.46f, 0.07f), new Vector2(0.70f, 0.23f));
        buttonObject.GetComponent<Image>().color = new Color(0.22f, 0.27f, 0.38f, 1f);
        _resetButton = buttonObject.GetComponent<Button>();
        _resetButton.onClick.AddListener(() => ResetRequested?.Invoke());

        TextMeshProUGUI buttonText = CreateText(buttonRect, "Label", 20f, FontStyles.Bold);
        buttonText.text = "やり直す";
        buttonText.alignment = TextAlignmentOptions.Center;
        SetRect(buttonText.rectTransform, Vector2.zero, Vector2.one);
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, float size, FontStyles style)
    {
        GameObject textObject = new(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.color = Color.white;
        text.margin = new Vector4(4f, 4f, 4f, 4f);
        return text;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
