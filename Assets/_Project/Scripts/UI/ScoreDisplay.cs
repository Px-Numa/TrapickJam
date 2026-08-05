using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class ScoreDisplay : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI _labelText;
    [SerializeField] private TextMeshProUGUI _scoreText;
    [SerializeField] private TextMeshProUGUI _gainText;

    [Header("Text")]
    [SerializeField] private string _label = "SCORE";
    [SerializeField] private string _scoreFormat = "{0:N0}";
    [SerializeField] private string _gainFormat = "+{0:N0}";
    [SerializeField] private Color _labelColor = new Color(0.93f, 0.84f, 0.62f, 0.98f);
    [SerializeField] private Color _textColor = new Color(1f, 0.86f, 0.38f, 1f);
    [SerializeField] private Color _scoreFlashColor = new Color(1f, 0.96f, 0.68f, 1f);
    [SerializeField] private Color _gainColor = new Color(0.97f, 0.72f, 0.28f, 1f);
    [SerializeField] private Color _largeGainColor = new Color(1f, 0.9f, 0.48f, 1f);
    [SerializeField, Min(1f)] private float _labelFontSize = 34f;
    [SerializeField, Min(1f)] private float _fontSize = 46f;

    [Header("Layout")]
    [SerializeField] private Vector2 _hudPosition = new Vector2(228f, -126f);
    [SerializeField] private Vector2 _hudSize = new Vector2(560f, 68f);
    [SerializeField] private Vector2 _labelPosition = new Vector2(0f, -4f);
    [SerializeField] private Vector2 _labelSize = new Vector2(132f, 58f);
    [SerializeField] private Vector2 _scoreTextPosition = new Vector2(150f, 0f);
    [SerializeField] private Vector2 _scoreTextSize = new Vector2(-150f, 64f);
    [SerializeField] private Vector2 _gainTextPosition = new Vector2(340f, -4f);
    [SerializeField] private Vector2 _gainTextSize = new Vector2(250f, 54f);
    [SerializeField] private Color _gainOutlineColor = new Color(0.1f, 0.04f, 0.02f, 0.95f);
    [SerializeField, Min(0f)] private float _gainOutlineWidth = 0.16f;

    [Header("Feedback")]
    [SerializeField, Min(0)] private int _largeGainThreshold = 300;
    [SerializeField, Min(0.01f)] private float _countDuration = 0.28f;
    [SerializeField, Min(0.01f)] private float _largeCountDuration = 0.46f;
    [SerializeField, Min(1)] private int _countStep = 1;
    [SerializeField, Min(0.01f)] private float _gainPopupDuration = 1.05f;
    [SerializeField, Min(0f)] private float _gainPopupRise = 30f;
    [SerializeField, Min(0f)] private float _smallPulseScale = 0.055f;
    [SerializeField, Min(0f)] private float _largePulseScale = 0.11f;
    [SerializeField, Min(0.01f)] private float _pulseDuration = 0.24f;
    [SerializeField, Min(0)] private int _pulseVibrato = 8;
    [SerializeField, Min(0f)] private float _pulseElasticity = 0.55f;
    [SerializeField, Min(0.01f)] private float _normalGainScale = 1f;
    [SerializeField, Min(0.01f)] private float _largeGainScale = 1.12f;
    [SerializeField, Min(1)] private int _gainTextSizePercent = 112;

    private RectTransform _rectTransform;
    private RectTransform _gainRect;
    private CanvasGroup _gainGroup;
    private Tween _scoreTween;
    private Tween _pulseTween;
    private Sequence _gainSequence;
    private Sequence _scoreFlashSequence;
    private int _displayedScore;
    private int _lastScore;
    private bool _hasScore;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateForLoadedScene()
    {
        EnsureInScene();
    }

    public static void EnsureInScene()
    {
        ScoreDisplay existingDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        if (existingDisplay != null)
        {
            existingDisplay.AttachToHudParent();
            return;
        }

        PlayerFaceFeedback face = FindFirstObjectByType<PlayerFaceFeedback>(FindObjectsInactive.Include);
        if (face == null || face.transform.parent == null)
        {
            return;
        }

        GameObject displayObject = new GameObject("ScoreDisplay", typeof(RectTransform));
        displayObject.layer = face.gameObject.layer;
        displayObject.transform.SetParent(face.transform.parent, false);

        ScoreDisplay display = displayObject.AddComponent<ScoreDisplay>();
        display.ApplyDefaultLayoutIfNeeded();
    }

    private void Awake()
    {
        _rectTransform = (RectTransform)transform;
        AttachToHudParent();
        ApplyDefaultLayoutIfNeeded();
        EnsureView();
        Refresh(GameplayResultTracker.Instance != null
            ? GameplayResultTracker.Instance.CurrentResult
            : default);
    }

    private void OnEnable()
    {
        GameplayResultTracker.OnResultChanged += Refresh;
        GameplayResultTracker.OnScoreAdded += HandleScoreAdded;
        if (GameplayResultTracker.Instance != null)
        {
            Refresh(GameplayResultTracker.Instance.CurrentResult);
        }
    }

    private void OnDisable()
    {
        GameplayResultTracker.OnResultChanged -= Refresh;
        GameplayResultTracker.OnScoreAdded -= HandleScoreAdded;
        KillTweens();
    }

    private void OnDestroy()
    {
        KillTweens();
    }

    private void Refresh(GameplayResultSnapshot result)
    {
        EnsureView();

        int score = result.TotalScore;
        if (!_hasScore)
        {
            _hasScore = true;
            _lastScore = score;
            _displayedScore = score;
            SetScoreText(score);
            return;
        }

        _lastScore = score;

        if (score <= _displayedScore)
        {
            _displayedScore = score;
            SetScoreText(score);
            return;
        }

        PlayScoreCount(score, false);
    }

    private void ApplyDefaultLayoutIfNeeded()
    {
        if (_rectTransform == null)
        {
            _rectTransform = (RectTransform)transform;
        }

        _rectTransform.anchorMin = new Vector2(0f, 1f);
        _rectTransform.anchorMax = new Vector2(0f, 1f);
        _rectTransform.pivot = new Vector2(0f, 1f);
        _rectTransform.anchoredPosition = _hudPosition;
        _rectTransform.sizeDelta = _hudSize;
    }

    private void AttachToHudParent()
    {
        PlayerFaceFeedback face = FindFirstObjectByType<PlayerFaceFeedback>(FindObjectsInactive.Include);
        if (face == null || face.transform.parent == null || transform.parent == face.transform.parent)
        {
            return;
        }

        transform.SetParent(face.transform.parent, false);
    }

    private void EnsureView()
    {
        EnsureLabelText();
        EnsureScoreText();
        EnsureGainText();
    }

    private void EnsureLabelText()
    {
        if (_labelText == null)
        {
            _labelText = CreateText("ScoreLabel");
        }

        RectTransform rect = _labelText.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = _labelPosition;
        rect.sizeDelta = _labelSize;

        _labelText.text = _label;
        _labelText.alignment = TextAlignmentOptions.Left;
        _labelText.color = _labelColor;
        _labelText.fontSize = _labelFontSize;
        _labelText.fontStyle = FontStyles.Bold;
        _labelText.characterSpacing = 0f;
        _labelText.raycastTarget = false;
        ConfigureTextShadow(_labelText, new Vector2(2.5f, -3f), 0.6f);
    }

    private void EnsureScoreText()
    {
        if (_scoreText == null)
        {
            _scoreText = CreateText("ScoreText");
        }

        RectTransform textRect = _scoreText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = _scoreTextPosition;
        textRect.sizeDelta = _scoreTextSize;

        _scoreText.alignment = TextAlignmentOptions.Left;
        _scoreText.color = _textColor;
        _scoreText.fontSize = _fontSize;
        _scoreText.fontStyle = FontStyles.Bold;
        _scoreText.enableAutoSizing = true;
        _scoreText.fontSizeMin = 30f;
        _scoreText.fontSizeMax = _fontSize;
        _scoreText.raycastTarget = false;
        ConfigureTextShadow(_scoreText, new Vector2(3f, -4f), 0.68f);
    }

    private void EnsureGainText()
    {
        if (_gainText == null)
        {
            _gainText = CreateText("ScoreGainText");
        }

        _gainRect = _gainText.rectTransform;
        _gainRect.anchorMin = new Vector2(0f, 1f);
        _gainRect.anchorMax = new Vector2(0f, 1f);
        _gainRect.pivot = new Vector2(0f, 1f);
        _gainRect.anchoredPosition = _gainTextPosition;
        _gainRect.sizeDelta = _gainTextSize;

        _gainText.alignment = TextAlignmentOptions.Left;
        _gainText.color = _gainColor;
        _gainText.fontSize = 38f;
        _gainText.fontStyle = FontStyles.Bold;
        _gainText.richText = true;
        _gainText.outlineColor = _gainOutlineColor;
        _gainText.outlineWidth = _gainOutlineWidth;
        _gainText.enableAutoSizing = true;
        _gainText.fontSizeMin = 18f;
        _gainText.fontSizeMax = 44f;
        _gainText.raycastTarget = false;
        ConfigureTextShadow(_gainText, new Vector2(2f, -2.5f), 0.62f);

        _gainGroup = _gainText.GetComponent<CanvasGroup>();
        if (_gainGroup == null)
        {
            _gainGroup = _gainText.gameObject.AddComponent<CanvasGroup>();
        }

        _gainGroup.alpha = 0f;
        _gainGroup.blocksRaycasts = false;
        _gainGroup.interactable = false;
    }

    private void PlayScoreCount(int targetScore, bool isLargeGain)
    {
        _scoreTween?.Kill();
        float duration = isLargeGain ? _largeCountDuration : _countDuration;
        _scoreTween = DOTween.To(
                () => _displayedScore,
                value =>
                {
                    _displayedScore = SnapScore(value, targetScore);
                    SetScoreText(_displayedScore);
                },
                targetScore,
                duration)
            .SetEase(Ease.OutCubic)
            .OnComplete(() =>
            {
                _displayedScore = targetScore;
                SetScoreText(targetScore);
            })
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void PlayPulse(bool isLargeGain)
    {
        _pulseTween?.Kill();
        _rectTransform.localScale = Vector3.one;
        Vector3 punch = Vector3.one * (isLargeGain ? _largePulseScale : _smallPulseScale);
        _pulseTween = _rectTransform.DOPunchScale(punch, _pulseDuration, _pulseVibrato, _pulseElasticity)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void PlayGainPopup(int gain, bool isLargeGain)
    {
        _gainSequence?.Kill();

        _gainText.text = FormatGainText(gain);
        _gainText.color = isLargeGain ? _largeGainColor : _gainColor;
        _gainRect.anchoredPosition = _gainTextPosition;
        _gainRect.localScale = Vector3.one * (isLargeGain ? _largeGainScale : _normalGainScale);
        _gainGroup.alpha = 0f;

        _gainSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject);
        _gainSequence.Append(_gainGroup.DOFade(1f, 0.08f));
        _gainSequence.Join(_gainRect.DOAnchorPosY(_gainRect.anchoredPosition.y + _gainPopupRise, _gainPopupDuration)
            .SetEase(Ease.OutCubic));
        _gainSequence.Join(_gainRect.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
        _gainSequence.Append(_gainGroup.DOFade(0f, 0.22f));
    }

    private void PlayScoreFlash()
    {
        _scoreFlashSequence?.Kill();
        _scoreText.color = _scoreFlashColor;
        _scoreFlashSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject);
        _scoreFlashSequence.Append(DOTween.To(
            () => _scoreText.color,
            value => _scoreText.color = value,
            _textColor,
            0.38f));
    }

    private void HandleScoreAdded(int score, ScoreGainType type)
    {
        EnsureView();
        bool isLargeGain = score >= _largeGainThreshold || type == ScoreGainType.EnemyDefeat;

        // EnemyDefeat・ElementReaction・Overkill はそれぞれ ComboDisplay 側でまとめて演出するため、
        // ここでは「+N」ポップアップを二重に出さない（スコア数値のカウントアップ・発光は行う）。
        if (type != ScoreGainType.EnemyDefeat
            && type != ScoreGainType.ElementReaction
            && type != ScoreGainType.Overkill)
        {
            PlayGainPopup(score, isLargeGain);
        }

        PlayPulse(isLargeGain);
        if (isLargeGain)
        {
            PlayScoreFlash();
        }
    }

    private string FormatGainText(int gain)
    {
        return $"<size={_gainTextSizePercent}%>{string.Format(_gainFormat, gain)}</size>";
    }

    private void SetScoreText(int score)
    {
        _scoreText.text = string.Format(_scoreFormat, score);
    }

    private int SnapScore(int score, int targetScore)
    {
        if (_countStep <= 1 || score >= targetScore)
        {
            return score;
        }

        return Mathf.Min(targetScore, Mathf.FloorToInt(score / (float)_countStep) * _countStep);
    }

    private TextMeshProUGUI CreateText(string objectName)
    {
        Transform existing = transform.Find(objectName);
        GameObject textObject = existing != null
            ? existing.gameObject
            : new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));

        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(transform, false);
        return textObject.GetComponent<TextMeshProUGUI>();
    }

    private static void ConfigureTextShadow(TextMeshProUGUI text, Vector2 distance, float alpha)
    {
        Shadow shadow = text.GetComponent<Shadow>();
        if (shadow == null)
        {
            shadow = text.gameObject.AddComponent<Shadow>();
        }

        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = distance;
        shadow.useGraphicAlpha = true;
    }

    private void KillTweens()
    {
        _scoreTween?.Kill();
        _pulseTween?.Kill();
        _gainSequence?.Kill();
        _scoreFlashSequence?.Kill();
    }
}
