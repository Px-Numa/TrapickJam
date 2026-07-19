using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ComboDisplay : MonoBehaviour
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI _comboText;
    [SerializeField] private TextMeshProUGUI _multiplierText;
    [SerializeField] private float _hideDelay = 3.0f;
    [SerializeField, Min(0.1f)] private float _resultSummaryHoldDuration = 4.6f;
    [SerializeField, Min(0.05f)] private float _fadeOutDuration = 0.9f;
    [SerializeField, Range(0.1f, 1f)] private float _settledAlpha = 0.82f;
    [SerializeField] private Color _singleHitColor = new Color(0.98f, 0.86f, 0.56f, 1f);
    [SerializeField] private Color _comboHitColor = new Color(1f, 0.63f, 0.22f, 1f);
    [SerializeField] private Color _highComboColor = new Color(1f, 0.93f, 0.43f, 1f);
    [SerializeField] private Color _multiplierColor = new Color(0.82f, 0.92f, 1f, 0.98f);
    [SerializeField] private Color _bonusLabelColor = new Color(1f, 0.62f, 0.22f, 1f);
    [SerializeField] private Color _bonusValueColor = new Color(1f, 0.96f, 0.42f, 1f);
    [SerializeField] private Color _outlineColor = new Color(0.08f, 0.045f, 0.025f, 0.98f);
    [SerializeField, Min(0f)] private float _outlineWidth = 0.28f;

    [Header("Layout")]
    [SerializeField, Min(0.01f)] private float _revealDuration = 0.26f;

    [Header("Confetti")]
    [SerializeField] private bool _enableConfetti = true;
    [SerializeField] private int _confettiComboStart = 2;
    [SerializeField, Range(0f, 1f)] private float _confettiOpacity = 0.78f;
    [SerializeField, Min(0)] private int _maxConfetti = 80;
    [SerializeField] private Vector2 _confettiSizeRange = new Vector2(9f, 20f);
    [SerializeField] private float _confettiLifetime = 1.05f;

    private static readonly Color[] ConfettiColors =
    {
        new Color(1.00f, 0.86f, 0.16f, 1f),
        new Color(1.00f, 0.25f, 0.20f, 1f),
        new Color(0.45f, 0.88f, 1.00f, 1f),
        new Color(0.56f, 1.00f, 0.55f, 1f),
        new Color(1.00f, 0.58f, 0.92f, 1f),
        new Color(1.00f, 0.95f, 0.72f, 1f),
    };

    private static readonly Vector2 HudPosition = new Vector2(228f, -198f);
    private static readonly Vector2 DisplaySize = new Vector2(430f, 58f);

    private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>();
    private RectTransform _hudRoot;
    private RectTransform _textRect;
    private RectTransform _multiplierRect;
    private RectTransform _confettiRoot;
    private CanvasGroup _textGroup;
    private CanvasGroup _multiplierGroup;
    private Sequence _revealSequence;
    private Sequence _hideSequence;
    private Tween _settleTween;
    private Tween _resultFlushTween;
    private Vector2 _baseTextPosition;
    private Vector2 _baseMultiplierPosition;
    private int _pendingResultCombo;
    private int _recentDefeatCount;
    private int _recentDefeatScore;
    private float _hideTimer;

    private void OnEnable()
    {
        ComboTracker.OnAnyComboChanged += HandleComboChanged;
        GameplayResultTracker.OnComboEnded += HandleComboEnded;
        GameplayResultTracker.OnEnemyDefeatScoreAdded += HandleEnemyDefeatScoreAdded;
    }

    private void OnDisable()
    {
        ComboTracker.OnAnyComboChanged -= HandleComboChanged;
        GameplayResultTracker.OnComboEnded -= HandleComboEnded;
        GameplayResultTracker.OnEnemyDefeatScoreAdded -= HandleEnemyDefeatScoreAdded;
        KillTweens();
    }

    private void OnDestroy()
    {
        KillTweens();
        DestroyConfettiOverlay();
    }

    private void Start()
    {
        if (_comboText == null)
        {
            Debug.LogError($"{nameof(ComboDisplay)}: Combo text is not assigned.", this);
            enabled = false;
            return;
        }

        EnsureHudRoot();
        EnsureRichTextStyle();
        EnsureMultiplierText();
        ApplyHudLayout();

        if (_enableConfetti)
        {
            BuildConfettiOverlay();
        }

        SetVisible(false);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (_hideTimer > 0.0f)
        {
            _hideTimer -= dt;
            if (_hideTimer <= 0.0f)
            {
                PlayHideFade();
            }
        }

        UpdateConfetti(dt);
    }

    private void HandleComboChanged(int combo)
    {
        if (_comboText == null)
        {
            return;
        }

        if (_textGroup == null)
        {
            EnsureRichTextStyle();
        }

        if (_multiplierText == null || _multiplierGroup == null)
        {
            EnsureMultiplierText();
        }

        EnsureHudRoot();
        ApplyHudLayout();

        if (combo > 0)
        {
            _comboText.text = combo >= 2 ? $"{combo} HIT!!" : $"{combo} HIT";
            _multiplierText.text = FormatMultiplier(GameplayResultTracker.GetComboScoreMultiplier(combo));
            ApplyComboStyle(combo);
            SetVisible(true);
            PlayReveal(combo);

            if (_enableConfetti && combo >= _confettiComboStart)
            {
                SpawnConfetti(GetConfettiBurstCount(combo), combo);
            }
        }
        else
        {
            StartHideCountdown();
        }

        if (combo > 0)
        {
            StartHideCountdown();
        }
    }

    private void EnsureRichTextStyle()
    {
        if (_hudRoot != null && _comboText.transform.parent != _hudRoot)
        {
            _comboText.transform.SetParent(_hudRoot, false);
        }

        _textRect = _comboText.rectTransform;
        _baseTextPosition = Vector2.zero;

        _comboText.fontStyle = FontStyles.Bold;
        _comboText.richText = true;
        _comboText.enableAutoSizing = true;
        _comboText.fontSize = Mathf.Max(_comboText.fontSize, 38f);
        _comboText.fontSizeMin = 26f;
        _comboText.fontSizeMax = 44f;
        _comboText.outlineColor = _outlineColor;
        _comboText.outlineWidth = _outlineWidth;
        _comboText.alignment = TextAlignmentOptions.Left;
        _comboText.raycastTarget = false;

        Shadow shadow = _comboText.GetComponent<Shadow>();
        if (shadow == null)
        {
            shadow = _comboText.gameObject.AddComponent<Shadow>();
        }

        shadow.effectColor = new Color(0f, 0f, 0f, 0.62f);
        shadow.effectDistance = new Vector2(3f, -4f);
        shadow.useGraphicAlpha = true;

        _textGroup = _comboText.GetComponent<CanvasGroup>();
        if (_textGroup == null)
        {
            _textGroup = _comboText.gameObject.AddComponent<CanvasGroup>();
        }

        _textGroup.blocksRaycasts = false;
        _textGroup.interactable = false;
    }

    private void EnsureMultiplierText()
    {
        if (_multiplierText == null)
        {
            Transform existing = _hudRoot != null ? _hudRoot.Find("ComboMultiplierText") : transform.Find("ComboMultiplierText");
            GameObject multiplierObject = existing != null
                ? existing.gameObject
                : new GameObject("ComboMultiplierText", typeof(RectTransform), typeof(TextMeshProUGUI));

            multiplierObject.layer = _hudRoot != null ? _hudRoot.gameObject.layer : gameObject.layer;
            multiplierObject.transform.SetParent(_hudRoot != null ? _hudRoot : transform, false);
            _multiplierText = multiplierObject.GetComponent<TextMeshProUGUI>();
        }
        else if (_hudRoot != null && _multiplierText.transform.parent != _hudRoot)
        {
            _multiplierText.transform.SetParent(_hudRoot, false);
        }

        _multiplierRect = _multiplierText.rectTransform;
        _baseMultiplierPosition = new Vector2(210f, 0f);

        _multiplierText.alignment = TextAlignmentOptions.Left;
        _multiplierText.color = _multiplierColor;
        _multiplierText.fontSize = 30f;
        _multiplierText.fontStyle = FontStyles.Bold;
        _multiplierText.richText = true;
        _multiplierText.enableAutoSizing = true;
        _multiplierText.fontSizeMin = 22f;
        _multiplierText.fontSizeMax = 34f;
        _multiplierText.outlineColor = _outlineColor;
        _multiplierText.outlineWidth = 0.22f;
        _multiplierText.raycastTarget = false;
        ConfigureTextShadow(_multiplierText, new Vector2(2f, -2.5f), 0.58f);

        _multiplierGroup = _multiplierText.GetComponent<CanvasGroup>();
        if (_multiplierGroup == null)
        {
            _multiplierGroup = _multiplierText.gameObject.AddComponent<CanvasGroup>();
        }

        _multiplierGroup.blocksRaycasts = false;
        _multiplierGroup.interactable = false;
    }

    private void ApplyComboStyle(int combo)
    {
        bool highCombo = combo >= 5;
        _comboText.color = highCombo
            ? _highComboColor
            : combo >= 2
                ? _comboHitColor
                : _singleHitColor;

        _comboText.characterSpacing = combo >= 5 ? 4f : 1.5f;
        _multiplierText.color = highCombo ? _highComboColor : _multiplierColor;
    }

    private void HandleComboEnded(int combo)
    {
        if (combo < 2 || _comboText == null)
        {
            return;
        }

        if (_textGroup == null)
        {
            EnsureRichTextStyle();
        }

        if (_multiplierText == null || _multiplierGroup == null)
        {
            EnsureMultiplierText();
        }

        _pendingResultCombo = Mathf.Max(_pendingResultCombo, combo);
        ScheduleResultSummary();

        if (_enableConfetti && combo >= _confettiComboStart)
        {
            SpawnConfetti(GetConfettiBurstCount(combo), combo);
        }
    }

    private void HandleEnemyDefeatScoreAdded(int score)
    {
        _recentDefeatCount++;
        _recentDefeatScore += score;
        ScheduleResultSummary();
    }

    private void ScheduleResultSummary()
    {
        if (_resultFlushTween != null && _resultFlushTween.IsActive())
        {
            return;
        }

        _resultFlushTween = DOVirtual.DelayedCall(
                0.05f,
                PlayResultSummary)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void PlayResultSummary()
    {
        if (_comboText == null)
        {
            return;
        }

        if (_textGroup == null)
        {
            EnsureRichTextStyle();
        }

        if (_multiplierText == null || _multiplierGroup == null)
        {
            EnsureMultiplierText();
        }

        EnsureHudRoot();
        ApplyHudLayout();

        int combo = _pendingResultCombo;
        bool hasCombo = combo >= 2;
        bool hasDefeat = _recentDefeatCount > 0;
        if (!hasCombo && !hasDefeat)
        {
            return;
        }

        string labelText = hasCombo ? "COMBO\nBONUS" : string.Empty;
        string valueText = hasCombo
            ? $"<color=#FFF06B>{combo}</color> HIT\n<color=#FFF06B>x{Mathf.RoundToInt(GameplayResultTracker.GetComboScoreMultiplier(combo))}</color>"
            : string.Empty;

        if (hasDefeat)
        {
            labelText = string.IsNullOrEmpty(labelText)
                ? "DEFEAT"
                : $"{labelText}\nDEFEAT";
            valueText = string.IsNullOrEmpty(valueText)
                ? $"<color=#FFF06B>x{_recentDefeatCount}</color>   <color=#FFF06B>+{_recentDefeatScore:N0}</color>"
                : $"{valueText}\n<color=#FFF06B>x{_recentDefeatCount}</color>   <color=#FFF06B>+{_recentDefeatScore:N0}</color>";
        }

        _comboText.text = labelText;
        _multiplierText.text = valueText;
        _comboText.color = _bonusLabelColor;
        _multiplierText.color = _bonusValueColor;
        _comboText.characterSpacing = 1.5f;
        SetVisible(true);
        PlayReveal(Mathf.Max(combo, _recentDefeatCount));
        _hideTimer = Mathf.Max(_hideTimer, _resultSummaryHoldDuration);
        _pendingResultCombo = 0;
        _recentDefeatCount = 0;
        _recentDefeatScore = 0;
    }

    private void PlayReveal(int combo)
    {
        _revealSequence?.Kill();
        _hideSequence?.Kill();

        bool highCombo = combo >= 5;
        float startScale = highCombo ? 1.24f : 1.14f;
        float punchStrength = highCombo ? 0.16f : 0.09f;

        _textRect.anchoredPosition = _baseTextPosition;
        _multiplierRect.anchoredPosition = _baseMultiplierPosition;
        _textRect.localScale = Vector3.one * startScale;
        _multiplierRect.localScale = Vector3.one * (highCombo ? 1.12f : 1.04f);
        _textGroup.alpha = 0f;
        _multiplierGroup.alpha = 0f;

        _revealSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject);
        _revealSequence.Append(_textGroup.DOFade(1f, 0.06f));
        _revealSequence.Join(_multiplierGroup.DOFade(1f, 0.08f));
        _revealSequence.Join(_textRect.DOScale(1f, _revealDuration).SetEase(Ease.OutBack));
        _revealSequence.Join(_multiplierRect.DOScale(1f, _revealDuration).SetEase(Ease.OutBack));
        _revealSequence.Append(_textRect.DOPunchScale(Vector3.one * punchStrength, 0.2f, 7, 0.45f));
        _revealSequence.Join(_multiplierRect.DOPunchScale(Vector3.one * (punchStrength * 0.7f), 0.2f, 7, 0.45f));
        _revealSequence.AppendCallback(PlaySettledState);

        if (highCombo)
        {
            _revealSequence.Join(_textRect.DOPunchAnchorPos(new Vector2(10f, 0f), 0.2f, 8, 0.35f));
            _revealSequence.Join(_multiplierRect.DOPunchAnchorPos(new Vector2(8f, 0f), 0.2f, 8, 0.35f));
        }
    }

    private void ApplyHudLayout()
    {
        EnsureHudRoot();
        if (_hudRoot == null)
        {
            return;
        }

        _hudRoot.anchorMin = new Vector2(0f, 1f);
        _hudRoot.anchorMax = new Vector2(0f, 1f);
        _hudRoot.pivot = new Vector2(0f, 1f);
        _hudRoot.anchoredPosition = HudPosition;
        _hudRoot.sizeDelta = new Vector2(DisplaySize.x, 96f);

        _textRect.anchorMin = new Vector2(0f, 1f);
        _textRect.anchorMax = new Vector2(0f, 1f);
        _textRect.pivot = new Vector2(0f, 1f);
        _textRect.anchoredPosition = _baseTextPosition;
        _textRect.sizeDelta = new Vector2(204f, 96f);

        _multiplierRect.anchorMin = new Vector2(0f, 1f);
        _multiplierRect.anchorMax = new Vector2(0f, 1f);
        _multiplierRect.pivot = new Vector2(0f, 1f);
        _multiplierRect.anchoredPosition = _baseMultiplierPosition;
        _multiplierRect.sizeDelta = new Vector2(190f, 96f);
    }

    private void EnsureHudRoot()
    {
        if (_hudRoot != null)
        {
            return;
        }

        PlayerFaceFeedback face = FindFirstObjectByType<PlayerFaceFeedback>(FindObjectsInactive.Include);
        if (face == null || face.transform.parent == null)
        {
            return;
        }

        Transform existing = face.transform.parent.Find("ComboHudDisplay");
        GameObject rootObject = existing != null
            ? existing.gameObject
            : new GameObject("ComboHudDisplay", typeof(RectTransform));

        rootObject.layer = face.gameObject.layer;
        rootObject.transform.SetParent(face.transform.parent, false);
        _hudRoot = rootObject.GetComponent<RectTransform>();
    }

    private void BuildConfettiOverlay()
    {
        DestroyConfettiOverlay();

        if (!(transform is RectTransform))
        {
            return;
        }

        GameObject rootObject = new GameObject("ComboConfettiOverlay", typeof(RectTransform), typeof(CanvasGroup));
        rootObject.layer = gameObject.layer;
        rootObject.transform.SetParent(transform, false);
        rootObject.transform.SetAsLastSibling();

        _confettiRoot = rootObject.GetComponent<RectTransform>();
        _confettiRoot.anchorMin = Vector2.zero;
        _confettiRoot.anchorMax = Vector2.one;
        _confettiRoot.offsetMin = Vector2.zero;
        _confettiRoot.offsetMax = Vector2.zero;
        _confettiRoot.pivot = new Vector2(0.5f, 0.5f);

        CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        for (int i = 0; i < _maxConfetti; i++)
        {
            Image image = CreateConfettiImage(_confettiRoot);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.gameObject.SetActive(false);

            _confetti.Add(new ConfettiPiece
            {
                Rect = rect,
                Image = image
            });
        }
    }

    private void DestroyConfettiOverlay()
    {
        _confetti.Clear();

        if (_confettiRoot == null)
        {
            return;
        }

        GameObject rootObject = _confettiRoot.gameObject;
        _confettiRoot = null;

        if (Application.isPlaying)
        {
            Destroy(rootObject);
        }
        else
        {
            DestroyImmediate(rootObject);
        }
    }

    private Image CreateConfettiImage(Transform parent)
    {
        GameObject imageObject = new GameObject("Confetti", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = gameObject.layer;
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = null;
        image.color = Color.clear;
        return image;
    }

    private void SpawnConfetti(int count, int combo)
    {
        if (_confettiRoot == null)
        {
            return;
        }

        Vector2 size = _confettiRoot.rect.size;
        float combo01 = Mathf.Clamp01((combo - _confettiComboStart) / 3f);

        for (int i = 0; i < count; i++)
        {
            ConfettiPiece piece = GetInactiveConfetti();
            if (piece == null)
            {
                return;
            }

            bool fromLeft = Random.value < 0.5f;
            float edgeX = fromLeft ? -size.x * 0.54f : size.x * 0.54f;
            float y = Random.Range(-size.y * 0.18f, size.y * 0.38f);
            float inward = fromLeft ? Random.Range(190f, 440f) : Random.Range(-440f, -190f);
            float upward = Random.Range(70f, 250f) + combo01 * 90f;

            piece.Active = true;
            piece.Age = 0f;
            piece.Lifetime = _confettiLifetime + Random.Range(-0.22f, 0.32f);
            piece.Velocity = new Vector2(inward, upward);
            piece.Gravity = Random.Range(500f, 720f);
            piece.AngularVelocity = Random.Range(-500f, 500f);
            piece.BaseColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)];

            float confettiSize = Random.Range(_confettiSizeRange.x, _confettiSizeRange.y);
            piece.Rect.gameObject.SetActive(true);
            piece.Rect.anchoredPosition = new Vector2(edgeX, y);
            piece.Rect.sizeDelta = new Vector2(confettiSize * Random.Range(0.55f, 1.15f), confettiSize);
            piece.Rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
            piece.Image.color = WithAlpha(piece.BaseColor, _confettiOpacity);
        }
    }

    private ConfettiPiece GetInactiveConfetti()
    {
        for (int i = 0; i < _confetti.Count; i++)
        {
            if (!_confetti[i].Active)
            {
                return _confetti[i];
            }
        }

        return null;
    }

    private void UpdateConfetti(float dt)
    {
        for (int i = 0; i < _confetti.Count; i++)
        {
            ConfettiPiece piece = _confetti[i];
            if (!piece.Active)
            {
                continue;
            }

            piece.Age += dt;
            if (piece.Age >= piece.Lifetime)
            {
                piece.Active = false;
                piece.Rect.gameObject.SetActive(false);
                continue;
            }

            piece.Velocity += Vector2.down * piece.Gravity * dt;
            piece.Rect.anchoredPosition += piece.Velocity * dt;
            piece.Rect.localEulerAngles += new Vector3(0f, 0f, piece.AngularVelocity * dt);

            float fade = 1f - Mathf.SmoothStep(0.68f, 1f, piece.Age / piece.Lifetime);
            piece.Image.color = WithAlpha(piece.BaseColor, fade * _confettiOpacity);
        }
    }

    private int GetConfettiBurstCount(int combo)
    {
        int bonus = Mathf.Clamp(combo - _confettiComboStart, 0, 3) * 5;
        return 14 + bonus;
    }

    private Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private void SetVisible(bool visible)
    {
        if (_comboText != null)
        {
            _comboText.gameObject.SetActive(visible);
        }

        if (_multiplierText != null)
        {
            _multiplierText.gameObject.SetActive(visible);
        }
    }

    private void StartHideCountdown()
    {
        _hideTimer = Mathf.Max(_hideTimer, _hideDelay);
    }

    private void PlaySettledState()
    {
        _settleTween?.Kill();
        _settleTween = DOTween.To(
                () => _textGroup.alpha,
                value =>
                {
                    _textGroup.alpha = value;
                    _multiplierGroup.alpha = value;
                },
                _settledAlpha,
                0.35f)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void PlayHideFade()
    {
        _hideSequence?.Kill();
        _hideSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject);
        _hideSequence.Append(_textGroup.DOFade(0f, _fadeOutDuration).SetEase(Ease.OutCubic));
        _hideSequence.Join(_multiplierGroup.DOFade(0f, _fadeOutDuration).SetEase(Ease.OutCubic));
        _hideSequence.OnComplete(() => SetVisible(false));
    }

    private void KillTweens()
    {
        _revealSequence?.Kill();
        _hideSequence?.Kill();
        _settleTween?.Kill();
        _resultFlushTween?.Kill();
    }

    private static string FormatMultiplier(float multiplier)
    {
        return $"x{Mathf.RoundToInt(Mathf.Max(1f, multiplier))}";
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

    private sealed class ConfettiPiece
    {
        public RectTransform Rect;
        public Image Image;
        public Vector2 Velocity;
        public Color BaseColor;
        public float Gravity;
        public float AngularVelocity;
        public float Lifetime;
        public float Age;
        public bool Active;
    }
}
