using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
    [SerializeField] private Color _overkillLabelColor = new Color(1f, 0.30f, 0.30f, 1f);
    [SerializeField] private Color _overkillValueColor = new Color(1f, 0.86f, 0.30f, 1f);
    // COMBO BONUS / DEFEAT を見せてから OVERKILL BONUS!! へ差し替えるまでの待ち時間。
    [SerializeField, Min(0f)] private float _overkillSummaryDelay = 0.6f;
    [SerializeField] private Color _outlineColor = new Color(0.08f, 0.045f, 0.025f, 0.98f);
    [SerializeField, Min(0f)] private float _outlineWidth = 0.28f;

    [Header("Layout")]
    [SerializeField, Min(0.01f)] private float _revealDuration = 0.26f;

    [Header("Confetti")]
    [SerializeField] private bool _enableConfetti = true;
    [SerializeField] private int _confettiComboStart = 2;
    [SerializeField, Range(0f, 1f)] private float _confettiOpacity = 0.78f;
    [SerializeField, Min(0)] private int _maxConfetti = 150;
    [SerializeField] private Vector2 _confettiSizeRange = new Vector2(9f, 20f);
    [SerializeField] private float _confettiLifetime = 1.05f;

    [Header("Cheer Stickmen")]
    [SerializeField] private bool _enableCheerStickmen = true;
    [SerializeField] private Sprite _cheerStickmanSprite;
    [SerializeField] private Material _cheerStickmanMaterial;
    [SerializeField, Min(0)] private int _maxCheerStickmen = 48;
    [SerializeField] private Vector2 _cheerStickmanSizeRange = new Vector2(190f, 270f);
    [SerializeField] private Vector2 _cheerStickmanLifetimeRange = new Vector2(1.15f, 1.75f);
    [SerializeField] private Vector2 _cheerStickmanOpacityRange = new Vector2(0.42f, 0.66f);
    [SerializeField, Range(0.02f, 0.4f)] private float _cheerStickmanVisibleRiseRatio = 0.095f;
    [SerializeField, Range(0.02f, 0.25f)] private float _cheerStickmanEdgeInsetRatio = 0.05f;

    [Header("Cheer Sounds")]
    [SerializeField] private AudioClip _twoThreeComboDefeatCheerClip;
    [SerializeField] private AudioClip _fourPlusComboDefeatCheerClip;
    [SerializeField, Range(0f, 3f)] private float _defeatCheerVolume = 1.35f;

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
    private const string ComboManAssetPath = "Assets/_Project/Images/ComboMan/ComboMan.png";
    private const string TwoThreeComboDefeatCheerClipGuid = "1c8d5bce5ce760646b03585ecda18655";
    private const string FourPlusComboDefeatCheerClipGuid = "b1ee956b885fd604199fc0f9b46a823d";
    private const int CheerStickmanDefeatComboStart = 2;

    private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>();
    private readonly List<CheerStickman> _cheerStickmen = new List<CheerStickman>();
    private RectTransform _hudRoot;
    private RectTransform _textRect;
    private RectTransform _multiplierRect;
    private RectTransform _cheerStickmanRoot;
    private RectTransform _confettiRoot;
    private CanvasGroup _textGroup;
    private CanvasGroup _multiplierGroup;
    private Sequence _revealSequence;
    private Sequence _hideSequence;
    private Tween _settleTween;
    private Tween _resultFlushTween;
    private Tween _overkillFlushTween;
    private Material _generatedCheerStickmanMaterial;
    private Vector2 _baseTextPosition;
    private Vector2 _baseMultiplierPosition;
    private int _pendingResultCombo;
    private int _recentDefeatCount;
    private int _recentDefeatScore;
    // 同時に死亡した敵のオーバーキルボーナスを合算してから1回で見せるための待ち箱。
    private int _pendingOverkillScore;
    private float _hideTimer;

    private void OnEnable()
    {
        ComboTracker.OnAnyComboChanged += HandleComboChanged;
        GameplayResultTracker.OnComboEnded += HandleComboEnded;
        GameplayResultTracker.OnEnemyDefeatScoreAdded += HandleEnemyDefeatScoreAdded;
        GameplayResultTracker.OnEnemyDefeatedWithCombo += HandleEnemyDefeatedWithCombo;
        GameplayResultTracker.OnScoreAdded += HandleScoreAdded;
    }

    private void OnDisable()
    {
        ComboTracker.OnAnyComboChanged -= HandleComboChanged;
        GameplayResultTracker.OnComboEnded -= HandleComboEnded;
        GameplayResultTracker.OnEnemyDefeatScoreAdded -= HandleEnemyDefeatScoreAdded;
        GameplayResultTracker.OnEnemyDefeatedWithCombo -= HandleEnemyDefeatedWithCombo;
        GameplayResultTracker.OnScoreAdded -= HandleScoreAdded;
        KillTweens();
    }

    private void OnDestroy()
    {
        KillTweens();
        DestroyCheerStickmanOverlay();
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
        EnsureCheerStickmanSprite();
        EnsureDefeatCheerAudioClips();

        if (_enableCheerStickmen)
        {
            BuildCheerStickmanOverlay();
        }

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

        UpdateCheerStickmen(dt);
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

    // 属性反応・オーバーキルで加算されたスコアを拾い、コンボボーナスと同じ体裁の別表示を出す。
    private void HandleScoreAdded(int score, ScoreGainType type)
    {
        if (type == ScoreGainType.ElementReaction)
        {
            PlayElementReactionSummary(score);
            return;
        }

        if (type != ScoreGainType.Overkill)
        {
            return;
        }

        // 同時死亡ぶんを合算する。表示は COMBO BONUS / DEFEAT を見せたあとに1回だけ。
        _pendingOverkillScore += score;
        ScheduleOverkillSummary();
    }

    private void HandleEnemyDefeatedWithCombo(int combo)
    {
        if (!_enableCheerStickmen || combo < CheerStickmanDefeatComboStart)
        {
            return;
        }

        SpawnCheerStickmen(GetCheerStickmanBurstCount(combo), combo);
        PlayDefeatCheerSound(combo);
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

        string labelText = hasCombo ? "COMBO\nBONUS!" : string.Empty;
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

    // オーバーキル表示は COMBO BONUS / DEFEAT のサマリより必ず後に出したいので、
    // サマリのバッファ（0.05秒）ぶんを足した時刻に予約する。
    private void ScheduleOverkillSummary()
    {
        if (_overkillFlushTween != null && _overkillFlushTween.IsActive())
        {
            return;
        }

        _overkillFlushTween = DOVirtual.DelayedCall(
                _overkillSummaryDelay + 0.05f,
                PlayOverkillSummary)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    // オーバーキルボーナスの表示。属性反応表示と同じ枠を流用し、
    // ラベル「OVERKILL / BONUS!!」と合算スコア「+N」へ差し替える。
    private void PlayOverkillSummary()
    {
        if (_pendingOverkillScore <= 0 || _comboText == null)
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

        _comboText.text = "OVERKILL\nBONUS!!";
        _multiplierText.text = $"+{_pendingOverkillScore:N0}";
        _comboText.color = _overkillLabelColor;
        _multiplierText.color = _overkillValueColor;
        _comboText.characterSpacing = 1.5f;
        SetVisible(true);

        // 高コンボ相当のリビール（強めのパンチ＋横揺れ）で、通常のボーナスと差をつける。
        PlayReveal(5);

        if (_enableConfetti)
        {
            SpawnConfetti(GetConfettiBurstCount(6), 6);
        }

        PlayOverkillSound();

        _hideTimer = Mathf.Max(_hideTimer, _resultSummaryHoldDuration);
        _pendingOverkillScore = 0;
    }

    private void PlayOverkillSound()
    {
        OverkillSettings settings = OverkillSettings.Resolve();
        if (settings.BonusSe == null || settings.BonusSeVolume <= 0f)
        {
            return;
        }

        PlayLayered2DSound(settings.BonusSe, settings.BonusSeVolume);
    }

    // 属性反応時の表示。コンボボーナスと同じテキスト枠・リビール演出を流用し、
    // ラベル「ELEMENT / COMBO!」と加算スコア「+N」を表示する。
    private void PlayElementReactionSummary(int score)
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

        _comboText.text = "ELEMENT\nCOMBO!";
        _multiplierText.text = $"+{score:N0}";
        _comboText.color = _bonusLabelColor;
        _multiplierText.color = _bonusValueColor;
        _comboText.characterSpacing = 1.5f;
        SetVisible(true);
        PlayReveal(2);
        _hideTimer = Mathf.Max(_hideTimer, _resultSummaryHoldDuration);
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

    private void BuildCheerStickmanOverlay()
    {
        DestroyCheerStickmanOverlay();

        RectTransform overlayParent = GetCheerStickmanOverlayParent();
        if (overlayParent == null)
        {
            return;
        }

        GameObject rootObject = new GameObject("ComboCheerStickmanOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        rootObject.layer = gameObject.layer;
        rootObject.transform.SetParent(overlayParent, false);
        rootObject.transform.SetAsFirstSibling();

        _cheerStickmanRoot = rootObject.GetComponent<RectTransform>();
        _cheerStickmanRoot.anchorMin = Vector2.zero;
        _cheerStickmanRoot.anchorMax = Vector2.one;
        _cheerStickmanRoot.offsetMin = Vector2.zero;
        _cheerStickmanRoot.offsetMax = Vector2.zero;
        _cheerStickmanRoot.pivot = new Vector2(0.5f, 0.5f);

        Canvas overlayCanvas = rootObject.GetComponent<Canvas>();
        Canvas parentCanvas = overlayParent.GetComponentInParent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = parentCanvas != null ? parentCanvas.sortingOrder - 1 : (int)CanvasLayer.HUD - 1;
        if (parentCanvas != null)
        {
            overlayCanvas.sortingLayerID = parentCanvas.sortingLayerID;
        }

        CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        for (int i = 0; i < _maxCheerStickmen; i++)
        {
            Image image = CreateStickmanImage(_cheerStickmanRoot);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.gameObject.SetActive(false);

            _cheerStickmen.Add(new CheerStickman
            {
                Rect = rect,
                Image = image
            });
        }
    }

    private RectTransform GetCheerStickmanOverlayParent()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null && canvas.transform is RectTransform canvasRect)
        {
            return canvasRect;
        }

        if (transform.parent is RectTransform parentRect)
        {
            return parentRect;
        }

        return transform as RectTransform;
    }

    private void DestroyCheerStickmanOverlay()
    {
        _cheerStickmen.Clear();

        if (_cheerStickmanRoot == null)
        {
            return;
        }

        GameObject rootObject = _cheerStickmanRoot.gameObject;
        _cheerStickmanRoot = null;

        if (Application.isPlaying)
        {
            Destroy(rootObject);
        }
        else
        {
            DestroyImmediate(rootObject);
        }
    }

    private Image CreateStickmanImage(Transform parent)
    {
        GameObject stickmanObject = new GameObject("CheerStickman", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        stickmanObject.layer = gameObject.layer;
        stickmanObject.transform.SetParent(parent, false);

        Image image = stickmanObject.GetComponent<Image>();
        image.raycastTarget = false;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.sprite = _cheerStickmanSprite;
        image.material = GetCheerStickmanMaterial();
        image.color = Color.clear;
        return image;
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

    private void SpawnCheerStickmen(int count, int combo)
    {
        EnsureCheerStickmanSprite();
        if (_cheerStickmanRoot == null || _cheerStickmanSprite == null)
        {
            return;
        }

        Vector2 size = _cheerStickmanRoot.rect.size;
        if (size.x <= 0f || size.y <= 0f)
        {
            return;
        }

        float combo01 = Mathf.Clamp01((combo - CheerStickmanDefeatComboStart) / 5f);

        for (int i = 0; i < count; i++)
        {
            CheerStickman stickman = GetInactiveCheerStickman();
            if (stickman == null)
            {
                return;
            }

            CheerStickmanSide side = ChooseCheerStickmanSide(i, count, combo);
            float sideScale = side == CheerStickmanSide.Bottom ? 0.72f : 0.78f;
            float visualSize = RandomRange(_cheerStickmanSizeRange) * sideScale * Mathf.Lerp(1f, 1.12f, combo01) * Random.Range(0.92f, 1.08f);
            float rowPosition = count <= 1 ? 0.5f : (float)i / (count - 1);
            Vector2 start;
            Vector2 target;
            GetCheerStickmanPopPositions(side, rowPosition, combo01, size, visualSize, out start, out target);

            Color baseColor = GetCheerStickmanColor(combo01, rowPosition);

            stickman.Active = true;
            stickman.Age = 0f;
            stickman.Lifetime = Mathf.Max(0.1f, RandomRange(_cheerStickmanLifetimeRange));
            stickman.StartPosition = start;
            stickman.TargetPosition = target;
            stickman.BaseAlpha = Mathf.Clamp01(RandomRange(_cheerStickmanOpacityRange));
            stickman.BaseRotation = GetCheerStickmanBaseRotation(side);
            stickman.WavePhase = Random.Range(0f, Mathf.PI * 2f);
            stickman.BaseColor = baseColor;
            stickman.StartScale = Random.Range(0.94f, 1.02f);
            stickman.PeakScale = Random.Range(1.03f, 1.1f);
            stickman.Side = side;

            stickman.Rect.gameObject.SetActive(true);
            stickman.Rect.sizeDelta = new Vector2(visualSize, visualSize);
            stickman.Rect.anchoredPosition = start;
            stickman.Rect.localScale = Vector3.one * stickman.StartScale;
            stickman.Rect.localEulerAngles = new Vector3(0f, 0f, stickman.BaseRotation);
            stickman.Image.sprite = _cheerStickmanSprite;
            stickman.Image.material = GetCheerStickmanMaterial();
            stickman.Image.color = WithAlpha(baseColor, 0f);
        }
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

    private CheerStickmanSide ChooseCheerStickmanSide(int index, int count, int combo)
    {
        float rowPosition = count <= 1 ? 0.5f : (float)index / (count - 1);
        float sideBand = combo >= CheerStickmanDefeatComboStart + 3 ? 0.16f : 0.11f;
        if (rowPosition < sideBand)
        {
            return CheerStickmanSide.Left;
        }

        if (rowPosition > 1f - sideBand)
        {
            return CheerStickmanSide.Right;
        }

        return CheerStickmanSide.Bottom;
    }

    private void GetCheerStickmanPopPositions(
        CheerStickmanSide side,
        float rowPosition,
        float combo01,
        Vector2 canvasSize,
        float visualSize,
        out Vector2 start,
        out Vector2 target)
    {
        float visibleRise = visualSize * _cheerStickmanVisibleRiseRatio;
        float edgeInsetX = canvasSize.x * _cheerStickmanEdgeInsetRatio;
        float edgeInsetY = canvasSize.y * _cheerStickmanEdgeInsetRatio;

        switch (side)
        {
            case CheerStickmanSide.Left:
            {
                float sideT = Mathf.InverseLerp(0f, 0.16f, rowPosition);
                float y = Mathf.Lerp(-canvasSize.y * 0.02f, -canvasSize.y * 0.5f, sideT) + Random.Range(-14f, 12f);
                float shownX = -canvasSize.x * 0.5f - visualSize * 0.08f + edgeInsetX * 0.18f + Random.Range(-18f, 2f);
                target = new Vector2(shownX, y);
                start = new Vector2(-canvasSize.x * 0.5f - visualSize * 0.7f, y - visualSize * 0.26f);
                break;
            }
            case CheerStickmanSide.Right:
            {
                float sideT = Mathf.InverseLerp(0.84f, 1f, rowPosition);
                float y = Mathf.Lerp(-canvasSize.y * 0.5f, -canvasSize.y * 0.02f, sideT) + Random.Range(-14f, 12f);
                float shownX = canvasSize.x * 0.5f + visualSize * 0.08f - edgeInsetX * 0.18f + Random.Range(-2f, 18f);
                target = new Vector2(shownX, y);
                start = new Vector2(canvasSize.x * 0.5f + visualSize * 0.7f, y - visualSize * 0.26f);
                break;
            }
            default:
            {
                float bottomT = Mathf.InverseLerp(0.11f, 0.89f, rowPosition);
                float x = Mathf.Lerp(-canvasSize.x * 0.48f, canvasSize.x * 0.48f, bottomT) + Random.Range(-22f, 22f);
                float rowLift = Random.value < Mathf.Lerp(0.08f, 0.2f, combo01) ? Random.Range(8f, 22f) : 0f;
                float centerDip = (1f - Mathf.Abs(bottomT - 0.5f) * 2f);
                centerDip = Mathf.SmoothStep(0f, 1f, centerDip);
                float shownY = -canvasSize.y * 0.5f + visibleRise * 0.74f + edgeInsetY + rowLift + Random.Range(-12f, 2f);
                shownY -= centerDip * visualSize * 0.22f;
                target = new Vector2(x, shownY);
                start = new Vector2(x + Random.Range(-14f, 14f), -canvasSize.y * 0.5f - visualSize * 0.58f);
                break;
            }
        }
    }

    private static float GetCheerStickmanBaseRotation(CheerStickmanSide side)
    {
        switch (side)
        {
            case CheerStickmanSide.Left:
                return Random.Range(-58f, -44f);
            case CheerStickmanSide.Right:
                return Random.Range(44f, 58f);
            default:
                return Random.Range(-4f, 4f);
        }
    }

    private static Vector2 GetCheerStickmanBobOffset(CheerStickmanSide side, float bob)
    {
        switch (side)
        {
            case CheerStickmanSide.Left:
                return new Vector2(Mathf.Abs(bob) * 7f, bob * 7f);
            case CheerStickmanSide.Right:
                return new Vector2(-Mathf.Abs(bob) * 7f, bob * 7f);
            default:
                return new Vector2(bob * 6f, Mathf.Abs(bob) * 10f);
        }
    }

    private static Color GetCheerStickmanColor(float combo01, float rowPosition)
    {
        Color lime = new Color(0.46f, 1.00f, 0.46f, 1f);
        Color mint = new Color(0.68f, 1.00f, 0.62f, 1f);
        Color yellow = new Color(1.00f, 0.92f, 0.12f, 1f);
        Color warmYellow = new Color(1.00f, 0.78f, 0.08f, 1f);
        float colorT = Mathf.PingPong(combo01 * 0.55f + rowPosition * 0.9f + Random.Range(-0.18f, 0.18f), 1f);
        Color baseColor = colorT < 0.5f
            ? Color.Lerp(lime, mint, colorT * 2f)
            : Color.Lerp(yellow, warmYellow, (colorT - 0.5f) * 2f);
        baseColor.a = 1f;
        return baseColor;
    }

    private CheerStickman GetInactiveCheerStickman()
    {
        for (int i = 0; i < _cheerStickmen.Count; i++)
        {
            if (!_cheerStickmen[i].Active)
            {
                return _cheerStickmen[i];
            }
        }

        return null;
    }

    private void UpdateCheerStickmen(float dt)
    {
        for (int i = 0; i < _cheerStickmen.Count; i++)
        {
            CheerStickman stickman = _cheerStickmen[i];
            if (!stickman.Active)
            {
                continue;
            }

            stickman.Age += dt;
            if (stickman.Age >= stickman.Lifetime)
            {
                stickman.Active = false;
                stickman.Rect.gameObject.SetActive(false);
                continue;
            }

            float normalizedAge = stickman.Age / stickman.Lifetime;
            float emerge = EaseOutBack(Mathf.Clamp01(normalizedAge / 0.22f));
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((normalizedAge - 0.76f) / 0.24f));
            Vector2 position = Vector2.LerpUnclamped(stickman.StartPosition, stickman.TargetPosition, emerge);
            position = Vector2.LerpUnclamped(position, stickman.StartPosition, sink);

            float wave = Mathf.Sin(normalizedAge * 20f + stickman.WavePhase);
            float bob = Mathf.Sin((normalizedAge * 6.5f + stickman.WavePhase) * Mathf.PI);
            Vector2 cheerOffset = GetCheerStickmanBobOffset(stickman.Side, bob);
            position += cheerOffset * (1f - sink);

            float alpha = stickman.BaseAlpha * Mathf.Clamp01(emerge) * (1f - Mathf.SmoothStep(0.82f, 1f, normalizedAge));
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normalizedAge / 0.16f));
            float scale = Mathf.Lerp(stickman.StartScale, stickman.PeakScale, settle) + bob * 0.035f;

            stickman.Rect.anchoredPosition = position;
            stickman.Rect.localScale = Vector3.one * Mathf.Max(0.05f, scale);
            stickman.Rect.localEulerAngles = new Vector3(0f, 0f, stickman.BaseRotation + wave * 3f);
            stickman.Image.color = WithAlpha(stickman.BaseColor, alpha);
        }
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
        int bonus = Mathf.Clamp(combo - _confettiComboStart, 0, 5) * 9;
        int highComboBonus = combo >= 5 ? 42 : 0;
        return 14 + bonus + highComboBonus;
    }

    private int GetCheerStickmanBurstCount(int combo)
    {
        if (combo <= 3)
        {
            return Random.Range(8, 12);
        }

        if (combo <= 4)
        {
            return Random.Range(12, 17);
        }

        int highComboBonus = Mathf.Clamp(combo - 5, 0, 5);
        return Random.Range(18, 24) + highComboBonus;
    }

    private void PlayDefeatCheerSound(int combo)
    {
        AudioClip clip = GetDefeatCheerClip(combo);
        if (clip == null || _defeatCheerVolume <= 0f)
        {
            return;
        }

        PlayLayered2DSound(clip, _defeatCheerVolume);
    }

    private AudioClip GetDefeatCheerClip(int combo)
    {
        if (combo >= 4)
        {
            return _fourPlusComboDefeatCheerClip != null
                ? _fourPlusComboDefeatCheerClip
                : _twoThreeComboDefeatCheerClip;
        }

        return combo >= 2 ? _twoThreeComboDefeatCheerClip : null;
    }

    private static void PlayLayered2DSound(AudioClip clip, float volume)
    {
        GameObject audioObject = new GameObject($"ComboDefeatCheerAudio_{clip.name}");
        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 0f;
        source.playOnAwake = false;

        float remainingVolume = volume;
        while (remainingVolume > 0f)
        {
            float layerVolume = Mathf.Min(remainingVolume, 1f);
            source.PlayOneShot(clip, layerVolume);
            remainingVolume -= layerVolume;
        }

        Destroy(audioObject, clip.length + 0.1f);
    }

    private void EnsureCheerStickmanSprite()
    {
        if (_cheerStickmanSprite != null)
        {
            return;
        }

#if UNITY_EDITOR
        _cheerStickmanSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ComboManAssetPath);
#endif
    }

    private void EnsureDefeatCheerAudioClips()
    {
#if UNITY_EDITOR
        if (_twoThreeComboDefeatCheerClip == null)
        {
            _twoThreeComboDefeatCheerClip = LoadAudioClipByGuid(TwoThreeComboDefeatCheerClipGuid);
        }

        if (_fourPlusComboDefeatCheerClip == null)
        {
            _fourPlusComboDefeatCheerClip = LoadAudioClipByGuid(FourPlusComboDefeatCheerClipGuid);
        }
#endif
    }

#if UNITY_EDITOR
    private static AudioClip LoadAudioClipByGuid(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path)
            ? null
            : AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
#endif

    private Material GetCheerStickmanMaterial()
    {
        if (_cheerStickmanMaterial != null)
        {
            return _cheerStickmanMaterial;
        }

        if (_generatedCheerStickmanMaterial != null)
        {
            return _generatedCheerStickmanMaterial;
        }

        Shader shader = Shader.Find("UI/ComboManKeyed");
        if (shader == null)
        {
            return null;
        }

        _generatedCheerStickmanMaterial = new Material(shader)
        {
            name = "Generated Combo Man Keyed",
            hideFlags = HideFlags.HideAndDontSave
        };
        return _generatedCheerStickmanMaterial;
    }

    private static float RandomRange(Vector2 range)
    {
        return Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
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
        _overkillFlushTween?.Kill();
    }

    private static string FormatMultiplier(float multiplier)
    {
        return $"x{Mathf.RoundToInt(Mathf.Max(1f, multiplier))}";
    }

    private static float EaseOutBack(float value)
    {
        const float overshoot = 1.70158f;
        float shifted = value - 1f;
        return 1f + shifted * shifted * ((overshoot + 1f) * shifted + overshoot);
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

    private sealed class CheerStickman
    {
        public RectTransform Rect;
        public Image Image;
        public Vector2 StartPosition;
        public Vector2 TargetPosition;
        public Color BaseColor;
        public float BaseAlpha;
        public float BaseRotation;
        public float WavePhase;
        public float StartScale;
        public float PeakScale;
        public float Lifetime;
        public float Age;
        public bool Active;
        public CheerStickmanSide Side;
    }

    private enum CheerStickmanSide
    {
        Bottom,
        Left,
        Right
    }
}
