using UnityEngine;
using DG.Tweening;

/// <summary>
/// タイトルロゴの常時モーション（ゆるやかな浮遊と呼吸するような拡縮）を担当するクラス。
/// ロゴが静止したまま置かれている印象を避けるために用いる。
///
/// 登場演出は汎用モジュール <see cref="UIAppearAnimation"/> が担当するため本クラスには含まない。
/// 登場の途中でモーションが始まらないよう、_startDelay に登場の所要時間を含めた値を設定すること。
/// マテリアルによる光の演出は <see cref="TitleLogoEffect"/> が担当する。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TitleLogoAnimation : MonoBehaviour
{
    [SerializeField]
    private float _startDelay = 1.6f; // 有効化されてからモーションを始めるまでの待ち時間

    // ============================
    // 浮遊
    // ============================

    [SerializeField]
    private float _floatAmplitude = 8f; // 上下に浮遊する振幅

    [SerializeField]
    private float _floatDuration = 3f; // 浮遊の片道にかける時間

    // ============================
    // 呼吸
    // ============================

    [SerializeField]
    private float _breathScale = 1.02f; // 呼吸で膨らむときの拡大率

    [SerializeField]
    private float _breathDuration = 2.4f; // 呼吸の片道にかける時間

    [SerializeField]
    private bool _useUnscaledTime = true; // Time.timeScale の影響を受けずに動かすか

    private RectTransform _rectTransform; // 位置と拡縮の対象

    private Vector2 _basePosition; // 浮遊の基準となる定位置
    private Vector3 _baseScale; // 呼吸の基準となる等倍スケール

    private Sequence _startSequence; // 開始待ちのトゥイーン
    private Tween _floatTween; // 浮遊のトゥイーン
    private Tween _breathTween; // 呼吸のトゥイーン

    private void Awake()
    {
        // 毎回取得しないよう起動時にキャッシュする
        _rectTransform = GetComponent<RectTransform>();

        // インスペクタで設定された配置を基準値として記憶しておく
        _basePosition = _rectTransform.anchoredPosition;
        _baseScale = _rectTransform.localScale;
    }

    private void OnEnable()
    {
        StartIdleMotionWithDelay();
    }

    private void OnDisable()
    {
        // 途中状態のまま止まらないよう、トゥイーンを破棄して基準値へ戻す
        KillTweens();
        ResetToBase();
    }

    private void OnDestroy()
    {
        KillTweens();
    }

    /// <summary>
    /// 待ち時間を置いてから常時モーションを開始する。
    /// </summary>
    private void StartIdleMotionWithDelay()
    {
        KillTweens();

        if (_startDelay <= 0f)
        {
            StartIdleMotion();
            return;
        }

        // 登場演出が終わるまで待ってからモーションに入る
        _startSequence = DOTween.Sequence().SetUpdate(_useUnscaledTime);
        _startSequence.AppendInterval(_startDelay);
        _startSequence.OnComplete(StartIdleMotion);
    }

    /// <summary>
    /// 浮遊と呼吸のループを開始する。
    /// </summary>
    public void StartIdleMotion()
    {
        _floatTween = _rectTransform
            .DOAnchorPosY(_basePosition.y + _floatAmplitude, _floatDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(_useUnscaledTime);

        _breathTween = _rectTransform
            .DOScale(_baseScale * _breathScale, _breathDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(_useUnscaledTime);
    }

    /// <summary>
    /// 実行中のトゥイーンをすべて破棄する。
    /// </summary>
    private void KillTweens()
    {
        _startSequence?.Kill();
        _startSequence = null;

        _floatTween?.Kill();
        _floatTween = null;

        _breathTween?.Kill();
        _breathTween = null;
    }

    /// <summary>
    /// 位置と拡縮を基準値へ戻す。
    /// </summary>
    private void ResetToBase()
    {
        if (_rectTransform == null)
        {
            return;
        }

        _rectTransform.anchoredPosition = _basePosition;
        _rectTransform.localScale = _baseScale;
    }
}
