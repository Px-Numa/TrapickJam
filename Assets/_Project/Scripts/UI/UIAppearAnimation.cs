using UnityEngine;
using DG.Tweening;

/// <summary>
/// UI要素をフェードインと拡縮で登場させる汎用モジュール。
/// 要素ごとに待ち時間を変えて取り付けることで、複数のUIを順番に登場させる演出を作れる。
///
/// 位置には一切触れない。
/// 浮遊やホップなど位置を扱う別モジュールと同居したときに、書き込みが競合しないようにするためである。
/// また初期状態の変更を Awake ではなく Start で行っている。
/// 他モジュールが Awake で基準値を記録する場合に、変更後の値を掴ませないための順序上の配慮である。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIAppearAnimation : MonoBehaviour
{
    [SerializeField]
    private float _appearDelay = 0f; // 有効化されてから登場を始めるまでの待ち時間

    [SerializeField]
    private float _appearDuration = 0.6f; // 登場にかける時間

    [SerializeField]
    private float _startScale = 1.15f; // 登場開始時の拡大率。ここから等倍へ収束する

    [SerializeField]
    private bool _useUnscaledTime = true; // Time.timeScale の影響を受けずに動かすか

    private RectTransform _rectTransform; // 拡縮の対象
    private CanvasGroup _canvasGroup; // フェードインに使う不透明度

    private Vector3 _baseScale; // 収束先となる等倍スケール
    private bool _baseInteractable; // 演出前の操作可否。完了時にこの値へ戻す
    private bool _baseBlocksRaycasts; // 演出前のレイキャスト遮断設定。完了時にこの値へ戻す
    private Sequence _sequence; // 登場演出のトゥイーン

    private void Awake()
    {
        // 毎回取得しないよう起動時にキャッシュする
        _rectTransform = GetComponent<RectTransform>();

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        // ここでは値を書き換えない。他モジュールが Awake で基準値を記録するため
        _baseScale = _rectTransform.localScale;
        _baseInteractable = _canvasGroup.interactable;
        _baseBlocksRaycasts = _canvasGroup.blocksRaycasts;
    }

    private void Start()
    {
        Play();
    }

    private void OnDisable()
    {
        KillTween();

        // 途中の状態で止まったまま残らないよう、完成形にしておく
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 1f;
            RestoreInteraction();
        }

        if (_rectTransform != null)
        {
            _rectTransform.localScale = _baseScale;
        }
    }

    private void OnDestroy()
    {
        KillTween();
    }

    /// <summary>
    /// 登場演出を再生する。
    /// </summary>
    public void Play()
    {
        if (_rectTransform == null || _canvasGroup == null)
        {
            return;
        }

        KillTween();

        // 開始状態：透明かつ少し大きい
        _canvasGroup.alpha = 0f;
        _rectTransform.localScale = _baseScale * _startScale;

        // 透明で見えていない間にボタンが押せてしまわないよう入力を止める。
        // 待ち時間が長いほど誤操作の余地が生まれるため、演出完了まで無効にしておく。
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        _sequence = DOTween.Sequence().SetUpdate(_useUnscaledTime);
        _sequence.AppendInterval(_appearDelay);
        _sequence.Append(_canvasGroup.DOFade(1f, _appearDuration).SetEase(Ease.OutQuad));
        _sequence.Join(_rectTransform.DOScale(_baseScale, _appearDuration).SetEase(Ease.OutBack));
        _sequence.OnComplete(RestoreInteraction);
    }

    /// <summary>
    /// 演出前の操作可否へ戻す。
    /// </summary>
    private void RestoreInteraction()
    {
        if (_canvasGroup == null)
        {
            return;
        }

        _canvasGroup.interactable = _baseInteractable;
        _canvasGroup.blocksRaycasts = _baseBlocksRaycasts;
    }

    /// <summary>
    /// 実行中のトゥイーンを破棄する。
    /// </summary>
    private void KillTween()
    {
        _sequence?.Kill();
        _sequence = null;
    }
}
