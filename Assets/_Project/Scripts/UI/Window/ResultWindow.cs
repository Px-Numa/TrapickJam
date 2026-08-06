using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DG.Tweening;
using TMPro;

/// <summary>
/// リザルト画面を管理するクラス。
/// </summary>
public class ResultWindow : UIWindowBase
{
    private enum ResultRank
    {
        A,
        S,
        SS,
        SSS,
    }

    [Serializable]
    private struct IntScoreStep
    {
        [SerializeField, Min(0)] private int _minimumValue;
        [SerializeField, Min(0)] private int _points;

        public int MinimumValue => _minimumValue;
        public int Points => Mathf.Max(0, _points);

        public IntScoreStep(int minimumValue, int points)
        {
            _minimumValue = minimumValue;
            _points = points;
        }
    }

    [Serializable]
    private struct TimeScoreStep
    {
        [SerializeField, Min(0f)] private float _maximumSeconds;
        [SerializeField, Min(0)] private int _points;

        public float MaximumSeconds => Mathf.Max(0f, _maximumSeconds);
        public int Points => Mathf.Max(0, _points);

        public TimeScoreStep(float maximumSeconds, int points)
        {
            _maximumSeconds = maximumSeconds;
            _points = points;
        }
    }

    [Serializable]
    private sealed class ResultRankSettings
    {
        [Header("トータルスコア（以上）")]
        [Tooltip("複数の段階を満たす場合は、最も高いポイントだけを採用します。")]
        [SerializeField] private IntScoreStep[] _totalScoreSteps =
        {
            new IntScoreStep(1000, 5),
            new IntScoreStep(5000, 10),
            new IntScoreStep(15000, 20),
        };

        [Header("最大コンボ数（以上）")]
        [Tooltip("複数の段階を満たす場合は、最も高いポイントだけを採用します。")]
        [SerializeField] private IntScoreStep[] _maxComboSteps =
        {
            new IntScoreStep(3, 5),
            new IntScoreStep(5, 10),
            new IntScoreStep(8, 20),
        };

        [Header("倒した敵の数（以上）")]
        [Tooltip("複数の段階を満たす場合は、最も高いポイントだけを採用します。")]
        [SerializeField] private IntScoreStep[] _defeatedEnemySteps =
        {
            new IntScoreStep(3, 5),
            new IntScoreStep(5, 10),
            new IntScoreStep(8, 20),
        };

        [Header("クリアタイム（秒以内）")]
        [Tooltip("複数の段階を満たす場合は、最も高いポイントだけを採用します。")]
        [SerializeField] private TimeScoreStep[] _clearTimeSteps =
        {
            new TimeScoreStep(180f, 5),
            new TimeScoreStep(120f, 10),
            new TimeScoreStep(60f, 20),
        };

        [Header("総合点のランク境界（以上）")]
        [SerializeField, Min(0)] private int _sMinimumPoints = 20;
        [SerializeField, Min(0)] private int _ssMinimumPoints = 40;
        [SerializeField, Min(0)] private int _sssMinimumPoints = 60;

        public ResultRank Evaluate(GameplayResultSnapshot result)
        {
            int points = GetBestPoints(result.TotalScore, _totalScoreSteps)
                + GetBestPoints(result.MaxCombo, _maxComboSteps)
                + GetBestPoints(result.DefeatedEnemyCount, _defeatedEnemySteps)
                + GetBestTimePoints(result.ClearTime, _clearTimeSteps);

            int sMinimum = Mathf.Max(0, _sMinimumPoints);
            int ssMinimum = Mathf.Max(sMinimum, _ssMinimumPoints);
            int sssMinimum = Mathf.Max(ssMinimum, _sssMinimumPoints);

            if (points >= sssMinimum)
            {
                return ResultRank.SSS;
            }

            if (points >= ssMinimum)
            {
                return ResultRank.SS;
            }

            if (points >= sMinimum)
            {
                return ResultRank.S;
            }

            // 展示用のため、どんな結果でも最低ランクは A とする。
            return ResultRank.A;
        }

        private static int GetBestPoints(int value, IntScoreStep[] steps)
        {
            int bestPoints = 0;
            if (steps == null)
            {
                return bestPoints;
            }

            foreach (IntScoreStep step in steps)
            {
                if (value >= step.MinimumValue)
                {
                    bestPoints = Mathf.Max(bestPoints, step.Points);
                }
            }

            return bestPoints;
        }

        private static int GetBestTimePoints(float clearTime, TimeScoreStep[] steps)
        {
            int bestPoints = 0;
            if (steps == null)
            {
                return bestPoints;
            }

            foreach (TimeScoreStep step in steps)
            {
                if (clearTime <= step.MaximumSeconds)
                {
                    bestPoints = Mathf.Max(bestPoints, step.Points);
                }
            }

            return bestPoints;
        }
    }

    [SerializeField] private ConfirmDialogWindow _confirmDialogWindow; //タイトルに戻る確認ダイアログ
    [SerializeField] private CanvasGroup _resultDisplay; //リザルト画面
    [SerializeField] private CanvasGroup _mouseGuide;

    [SerializeField] private Volume _volume;
    [SerializeField] private UISlideHider _hider;
    [SerializeField] private AudioClip _clearBgm;
    [SerializeField] private AudioSource _effect; //ゲームクリア効果音を流すスピーカー
    [SerializeField] private AudioClip _ping; //ピコーン
    [SerializeField] private AudioClip _cheers; //歓声
    [SerializeField] private AudioClip _applause; //拍手
    [SerializeField] private RectTransform _gameClearText;
    [Header("リザルト項目")]
    [SerializeField] private TMP_Text _score;
    [SerializeField] private TMP_Text _maxConbo;
    [SerializeField] private TMP_Text _nDefeatedEnemies;
    [SerializeField] private TMP_Text _clearTime;

    [Header("ランク設定")]
    [SerializeField] private ResultRankSettings _rankSettings = new ResultRankSettings();

    [Header("ランク表示")]
    [SerializeField] private Vector2 _rankStampPosition = new Vector2(-600f, 320f);
    [SerializeField] private Vector2 _rankStampSize = new Vector2(340f, 340f);
    [SerializeField, Range(-30f, 30f)] private float _rankStampAngle = -10f;
    [SerializeField, Min(0f)] private float _rankStampDelayAfterResults = 0.3f;
    [SerializeField, Min(0.1f)] private float _rankStampDuration = 0.4f;
    [SerializeField, Min(1f)] private float _rankStampStartScale = 2.8f;
    [SerializeField] private TMP_FontAsset _rankFont;
    [Header("ランク文字サイズ")]
    [SerializeField, Min(50f)] private float _rankSingleFontSize = 135f;
    [SerializeField, Min(50f)] private float _rankDoubleFontSize = 110f;
    [SerializeField, Min(50f)] private float _rankTripleFontSize = 86f;
    [Header("ランク文字位置")]
    [SerializeField] private Vector2 _rankAOffset = new Vector2(0f, 20f);
    [SerializeField] private Vector2 _rankSOffset = new Vector2(0f, 20f);
    [SerializeField] private Vector2 _rankSSOffset = new Vector2(0f, 18f);
    [SerializeField] private Vector2 _rankSSSOffset = new Vector2(0f, 20f);
    [Header("複数文字の字間")]
    [SerializeField] private float _rankSSCharacterSpacing = -10f;
    [SerializeField] private float _rankSSSCharacterSpacing = -14f;
    [Header("Rank Badge Images")]
    [SerializeField] private Sprite _rankABadge;
    [SerializeField] private Sprite _rankSBadge;
    [SerializeField] private Sprite _rankSSBadge;
    [SerializeField] private Sprite _rankSSSBadge;
    [SerializeField] private AudioClip _rankStampSound;
    [Tooltip("現在のランク音に重ねる着地音。罠設置と同じCueを指定します。")]
    [SerializeField] private FeedbackCue _rankStampImpactFeedback;

    DepthOfField dof;
    private IDisposable _gameplayLockToken;
    private bool _enabled = false; //確認ダイアログが開けるか
    private RectTransform _rankStampRoot;
    private CanvasGroup _rankStampCanvasGroup;
    private TMP_Text _rankShadowText;
    private TMP_Text _rankText;
    private Image _rankBadgeImage;
    private Sequence _rankStampSequence;
    private void Start()
    {
        _volume.profile.TryGet(out dof);
    }

    private void OnDestroy()
    {
        _rankStampSequence?.Kill();

        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Update()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null) return;
        if (!_enabled) return;

        OpenConfirmDialog(mouse);
    }
    public override bool Open()
    {
        if(base.Open())
        {
            _enabled = false;
            StartCoroutine(GameClear());

            return true;
        }
        else return false;
    }

    private void OpenConfirmDialog(Mouse mouse)
    {
        if (!mouse.leftButton.wasPressedThisFrame) return;

        if (!_confirmDialogWindow.IsOpen)
        {
            _uiManager.OpenWindow(_confirmDialogWindow);
        }
    }

    private IEnumerator GameClear()
    {
        //リザルト情報を格納
        GameplayResultSnapshot result = GameplayResultTracker.Instance.CurrentResult;
        _score.text = result.TotalScore.ToString();
        _maxConbo.text = result.MaxCombo.ToString();
        _nDefeatedEnemies.text = result.DefeatedEnemyCount.ToString();
        float clearTime = result.ClearTime; //タイマーストップ
        TimeSpan ts = TimeSpan.FromSeconds(clearTime);
        float fractional = clearTime - Mathf.Floor(clearTime);
        int fractional2Digits = Mathf.FloorToInt(fractional * 100f);
        _clearTime.text = $"{ts.Hours:00}:{ts.Minutes:00}:{ts.Seconds:00}:{fractional2Digits:00}";
        PrepareRankStamp(result);
        
        //キャラクターの動きを停止
        _gameplayLockToken = GameplayLock.Acquire();

        //BGMをフェードアウト
        yield return BGMManager.Instance?.FadeOutAsync(1.0f);

        //HUDのUIを隠す
        _hider.HideAllChildren();

        //間を発生
        yield return new WaitForSecondsRealtime(3.0f);

        //クリア効果音とBGMを流す
        yield return BGMManager.Instance?.FadeInAsync(_clearBgm, 0.0f);
        _gameClearText.DOScale(new Vector3(1, 1, 1), 0.5f)
            .SetEase(Ease.OutBack);
        _effect.PlayOneShot(_ping);
        _effect.PlayOneShot(_cheers);
        _effect.PlayOneShot(_applause);

        yield return new WaitForSecondsRealtime(3.0f);
        _gameClearText.DOScale(new Vector3(0, 0, 0), 0.5f)
            .SetEase(Ease.InOutBack);

        //間を発生
        yield return new WaitForSecondsRealtime(2.0f);

        //3D空間をぼかす
        EnableBlur();

        
        //リザルト画面を開く
        TimeController.Pause();
        _resultDisplay.DOFade(1, 1.0f)
                        .SetEase(Ease.OutQuart)
                        .SetUpdate(true);
        _resultDisplay.transform.DOLocalMove(new Vector3(0, 0, 0), 1.0f)
                                .SetEase(Ease.OutQuart)
                                .SetUpdate(true);
        
        // リザルト項目が見えた後、最後にランクをハンコのように表示する。
        yield return new WaitForSecondsRealtime(1.0f + _rankStampDelayAfterResults);
        ShowRankStamp();
        yield return new WaitForSecondsRealtime(_rankStampDuration + 0.25f);
        _mouseGuide.DOFade(1, 2.0f)
                        .SetEase(Ease.OutQuart)
                        .SetUpdate(true);

        _enabled = true;

        yield return null;
    }

    private void PrepareRankStamp(GameplayResultSnapshot result)
    {
        EnsureRankStampExists();

        _rankSettings ??= new ResultRankSettings();
        ResultRank rank = _rankSettings.Evaluate(result);

        _rankStampRoot.anchoredPosition = _rankStampPosition;
        _rankStampRoot.sizeDelta = _rankStampSize;
        _rankStampRoot.localScale = Vector3.one * _rankStampStartScale;
        _rankStampRoot.localRotation = Quaternion.Euler(0f, 0f, _rankStampAngle - 12f);
        _rankStampCanvasGroup.alpha = 0f;

        _rankShadowText.text = rank.ToString();
        _rankText.text = rank.ToString();
        ApplyRankStyle(rank);
    }

    private void ShowRankStamp()
    {
        if (_rankStampRoot == null)
        {
            return;
        }

        _rankStampSequence?.Kill();
        _rankStampSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(_rankStampRoot.gameObject);

        float impactDuration = Mathf.Max(0.08f, _rankStampDuration);
        float reboundDuration = Mathf.Max(0.08f, _rankStampDuration * 0.3f);

        _rankStampSequence.AppendCallback(PlayRankStampSound);
        _rankStampSequence.Append(_rankStampCanvasGroup.DOFade(1f, 0.06f));
        _rankStampSequence.Join(
            _rankStampRoot.DOScale(new Vector3(1.08f, 0.88f, 1f), impactDuration)
                .SetEase(Ease.InCubic));
        _rankStampSequence.Join(
            _rankStampRoot.DOLocalRotate(
                    new Vector3(0f, 0f, _rankStampAngle),
                    impactDuration)
                .SetEase(Ease.InCubic));
        _rankStampSequence.AppendCallback(PlayRankStampImpactSound);
        _rankStampSequence.Append(
            _rankStampRoot.DOScale(Vector3.one, reboundDuration)
                .SetEase(Ease.OutBack));
    }

    private void PlayRankStampSound()
    {
        AudioClip clip = _rankStampSound != null ? _rankStampSound : _ping;
        if (_effect != null && clip != null)
        {
            _effect.PlayOneShot(clip);
        }
    }

    private void PlayRankStampImpactSound()
    {
        if (_effect == null || _rankStampImpactFeedback == null || !_rankStampImpactFeedback.HasAudio)
        {
            return;
        }

        _effect.PlayOneShot(
            _rankStampImpactFeedback.AudioClip,
            _rankStampImpactFeedback.Volume);
    }

    private void EnsureRankStampExists()
    {
        if (_rankStampRoot != null)
        {
            return;
        }

        GameObject stampObject = new GameObject(
            "RankStamp",
            typeof(RectTransform),
            typeof(CanvasGroup));
        stampObject.layer = _resultDisplay.gameObject.layer;

        _rankStampRoot = stampObject.GetComponent<RectTransform>();
        _rankStampRoot.SetParent(_resultDisplay.transform, false);
        _rankStampRoot.anchorMin = new Vector2(0.5f, 0.5f);
        _rankStampRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _rankStampRoot.pivot = new Vector2(0.5f, 0.5f);
        _rankStampRoot.sizeDelta = _rankStampSize;

        _rankStampCanvasGroup = stampObject.GetComponent<CanvasGroup>();
        _rankStampCanvasGroup.interactable = false;
        _rankStampCanvasGroup.blocksRaycasts = false;

        CreateRankBadgeImage();

        _rankShadowText = CreateRankText(
            "RankShadow",
            "A",
            new Vector2(0.10f, 0.31f),
            new Vector2(0.90f, 0.65f),
            135f);
        _rankText = CreateRankText(
            "RankValue",
            "A",
            new Vector2(0.10f, 0.31f),
            new Vector2(0.90f, 0.65f),
            135f);

        _rankShadowText.rectTransform.anchoredPosition = new Vector2(5f, -6f);
        _rankShadowText.enableAutoSizing = true;
        _rankShadowText.fontSizeMin = 50f;
        _rankShadowText.fontSizeMax = _rankSingleFontSize;
        _rankShadowText.outlineWidth = 0.32f;

        _rankText.enableAutoSizing = true;
        _rankText.fontSizeMin = 50f;
        _rankText.fontSizeMax = _rankSingleFontSize;
        _rankText.outlineWidth = 0.28f;
    }

    private void CreateRankBadgeImage()
    {
        GameObject badgeObject = new GameObject(
            "RankBadge",
            typeof(RectTransform),
            typeof(Image));
        badgeObject.layer = _rankStampRoot.gameObject.layer;

        RectTransform badgeRect = badgeObject.GetComponent<RectTransform>();
        badgeRect.SetParent(_rankStampRoot, false);
        badgeRect.anchorMin = Vector2.zero;
        badgeRect.anchorMax = Vector2.one;
        badgeRect.offsetMin = Vector2.zero;
        badgeRect.offsetMax = Vector2.zero;

        _rankBadgeImage = badgeObject.GetComponent<Image>();
        _rankBadgeImage.preserveAspect = true;
        _rankBadgeImage.raycastTarget = false;
    }

    private TMP_Text CreateRankText(
        string objectName,
        string value,
        Vector2 anchorMin,
        Vector2 anchorMax,
        float fontSize)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = _rankStampRoot.gameObject.layer;

        RectTransform rectTransform = textObject.GetComponent<RectTransform>();
        rectTransform.SetParent(_rankStampRoot, false);
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.font = _rankFont != null ? _rankFont : _score.font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void ApplyRankStyle(ResultRank rank)
    {
        float fontSize = rank switch
        {
            ResultRank.SS => _rankDoubleFontSize,
            ResultRank.SSS => _rankTripleFontSize,
            _ => _rankSingleFontSize,
        };
        fontSize = Mathf.Max(50f, fontSize);
        _rankShadowText.fontSizeMax = fontSize;
        _rankText.fontSizeMax = fontSize;
        ApplyRankTextLayout(rank);

        Color32 mainColor;
        Color32 outlineColor;

        switch (rank)
        {
            case ResultRank.S:
                mainColor = new Color32(207, 216, 225, 255);
                outlineColor = new Color32(65, 73, 82, 255);
                break;
            case ResultRank.SS:
                mainColor = new Color32(235, 185, 65, 255);
                outlineColor = new Color32(92, 55, 12, 255);
                break;
            case ResultRank.SSS:
                mainColor = Color.white;
                outlineColor = new Color32(69, 36, 85, 255);
                break;
            default:
                mainColor = new Color32(255, 83, 72, 255);
                outlineColor = new Color32(76, 15, 12, 255);
                break;
        }

        _rankShadowText.color = new Color32(
            outlineColor.r,
            outlineColor.g,
            outlineColor.b,
            210);
        _rankShadowText.outlineColor = new Color32(25, 12, 12, 230);
        _rankShadowText.enableVertexGradient = false;
        _rankText.color = mainColor;
        _rankText.outlineColor = outlineColor;
        _rankText.enableVertexGradient = rank == ResultRank.SSS;

        if (rank == ResultRank.SSS)
        {
            _rankText.colorGradient = new VertexGradient(
                new Color32(255, 74, 111, 255),
                new Color32(255, 214, 64, 255),
                new Color32(64, 220, 255, 255),
                new Color32(183, 91, 255, 255));
        }

        _rankBadgeImage.sprite = GetRankBadge(rank);
        _rankBadgeImage.color = Color.white;
    }

    private void ApplyRankTextLayout(ResultRank rank)
    {
        Vector2 offset;
        float characterSpacing;

        switch (rank)
        {
            case ResultRank.S:
                offset = _rankSOffset;
                characterSpacing = 0f;
                break;
            case ResultRank.SS:
                offset = _rankSSOffset;
                characterSpacing = _rankSSCharacterSpacing;
                break;
            case ResultRank.SSS:
                offset = _rankSSSOffset;
                characterSpacing = _rankSSSCharacterSpacing;
                break;
            default:
                offset = _rankAOffset;
                characterSpacing = 0f;
                break;
        }

        _rankText.rectTransform.anchoredPosition = offset;
        _rankShadowText.rectTransform.anchoredPosition = offset + new Vector2(5f, -6f);
        _rankText.characterSpacing = characterSpacing;
        _rankShadowText.characterSpacing = characterSpacing;
    }

    private Sprite GetRankBadge(ResultRank rank)
    {
        return rank switch
        {
            ResultRank.S => _rankSBadge != null ? _rankSBadge : _rankABadge,
            ResultRank.SS => _rankSSBadge != null ? _rankSSBadge : _rankABadge,
            ResultRank.SSS => _rankSSSBadge != null ? _rankSSSBadge : _rankABadge,
            _ => _rankABadge,
        };
    }

    private void EnableBlur()
    {
        dof.active = true;
        dof.gaussianStart.value = 0f;
        dof.gaussianEnd.value = 2.0f;
        dof.gaussianMaxRadius.value = 2.0f;
    }
}
