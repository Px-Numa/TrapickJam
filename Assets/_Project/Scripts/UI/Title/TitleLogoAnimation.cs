using UnityEngine;
using DG.Tweening;

/// <summary>
/// タイトルロゴの登場演出と常時モーションを担当するクラス。
/// ロゴが静止したまま置かれている印象を避けるため、
/// シーン開始時にフェードインしながら定位置へ収束し、
/// その後はゆるやかな上下の浮遊と呼吸するような拡縮を続ける。
/// マテリアルによる光の演出は <see cref="TitleLogoEffect"/> が担当し、本クラスは Transform と不透明度のみ扱う。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TitleLogoAnimation : MonoBehaviour
{
    // ============================
    // 登場演出のパラメータ
    // ============================

    [SerializeField]
    private float _appearDuration = 0.8f; // 登場アニメーションにかける時間

    [SerializeField]
    private float _appearStartScale = 1.15f; // 登場開始時の拡大率。ここから等倍へ収束する

    [SerializeField]
    private float _appearStartOffsetY = 40f; // 登場開始時に定位置から上へずらす距離

    // ============================
    // 常時モーションのパラメータ
    // ============================

    [SerializeField]
    private float _floatAmplitude = 8f; // 上下に浮遊する振幅

    [SerializeField]
    private float _floatDuration = 3f; // 浮遊の片道にかける時間

    [SerializeField]
    private float _breathScale = 1.02f; // 呼吸で膨らむときの拡大率

    [SerializeField]
    private float _breathDuration = 2.4f; // 呼吸の片道にかける時間

    private RectTransform _rectTransform; // 位置と拡縮の対象
    private CanvasGroup _canvasGroup; // フェードイン用の不透明度制御

    private Vector2 _basePosition; // 浮遊の基準となる定位置
    private Vector3 _baseScale; // 呼吸の基準となる等倍スケール

    private Sequence _appearSequence; // 登場演出のトゥイーン
    private Tween _floatTween; // 浮遊のトゥイーン
    private Tween _breathTween; // 呼吸のトゥイーン

    private void Awake()
    {
        // 毎フレーム参照するコンポーネントは起動時にキャッシュする
        _rectTransform = GetComponent<RectTransform>();

        // フェードインに CanvasGroup を使う。付いていなければ自動で追加する
        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        // インスペクタで設定された配置を基準値として記憶しておく
        _basePosition = _rectTransform.anchoredPosition;
        _baseScale = _rectTransform.localScale;
    }

    private void OnEnable()
    {
        PlayAppear();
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
    /// 登場演出を再生する。完了後に常時モーションへ移行する。
    /// </summary>
    private void PlayAppear()
    {
        KillTweens();

        // 開始状態：透明・やや大きい・少し上
        _canvasGroup.alpha = 0f;
        _rectTransform.localScale = _baseScale * _appearStartScale;
        _rectTransform.anchoredPosition = _basePosition + Vector2.up * _appearStartOffsetY;

        // タイトル画面で Time.timeScale が 0 でも動くよう SetUpdate(true) を指定する
        _appearSequence = DOTween.Sequence().SetUpdate(true);
        _appearSequence.Append(_canvasGroup.DOFade(1f, _appearDuration).SetEase(Ease.OutQuad));
        _appearSequence.Join(_rectTransform.DOScale(_baseScale, _appearDuration).SetEase(Ease.OutBack));
        _appearSequence.Join(_rectTransform.DOAnchorPos(_basePosition, _appearDuration).SetEase(Ease.OutCubic));
        _appearSequence.OnComplete(StartIdleMotion);
    }

    /// <summary>
    /// 浮遊と呼吸のループを開始する。
    /// </summary>
    private void StartIdleMotion()
    {
        _floatTween = _rectTransform
            .DOAnchorPosY(_basePosition.y + _floatAmplitude, _floatDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);

        _breathTween = _rectTransform
            .DOScale(_baseScale * _breathScale, _breathDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    /// <summary>
    /// 実行中のトゥイーンをすべて破棄する。
    /// </summary>
    private void KillTweens()
    {
        _appearSequence?.Kill();
        _appearSequence = null;

        _floatTween?.Kill();
        _floatTween = null;

        _breathTween?.Kill();
        _breathTween = null;
    }

    /// <summary>
    /// 位置・拡縮・不透明度を基準値へ戻す。
    /// </summary>
    private void ResetToBase()
    {
        if (_rectTransform == null)
        {
            return;
        }

        _rectTransform.anchoredPosition = _basePosition;
        _rectTransform.localScale = _baseScale;

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 1f;
        }
    }
}
