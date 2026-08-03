using UnityEngine;

/// <summary>
/// ボタンが待機中に軽く跳ね続ける演出を担当するモジュール。
/// UIButtonSound や UIButtonAnimation と同じくボタンへ後付けする形で使う。
///
/// 意図的に DOTween を使わず Update で位置を計算している。
/// UIButtonAnimation がホバー・押下時に transform.DOKill() を呼ぶため、
/// トゥイーンでホップさせると入力のたびに巻き込まれて停止してしまうためである。
/// 本クラスは anchoredPosition のみを扱い、拡縮には触れないので UIButtonAnimation と共存できる。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIButtonIdleHop : MonoBehaviour
{
    [SerializeField]
    private float _hopHeight = 10f; // 跳ね上がる高さ

    [SerializeField]
    private float _hopDuration = 0.5f; // 1回の跳ねにかかる時間

    [SerializeField]
    private float _pauseDuration = 0.35f; // 跳ねと跳ねの間の静止時間

    [SerializeField]
    private bool _useUnscaledTime = true; // Time.timeScale の影響を受けずに動かすか

    [SerializeField]
    private float _startDelay = 0f; // 有効化されてから跳ね始めるまでの待ち時間

    private RectTransform _rectTransform; // 位置を動かす対象
    private Vector2 _basePosition; // 跳ねる前の基準位置
    private float _elapsedTime; // 1周期内の経過時間
    private float _startWaitTime; // 開始待ちの経過時間
    private bool _isHopEnabled = true; // ホップを再生するかどうか

    private void Awake()
    {
        // 毎フレーム参照するため起動時にキャッシュする
        _rectTransform = GetComponent<RectTransform>();

        // インスペクタで設定された配置を基準位置として記憶する
        _basePosition = _rectTransform.anchoredPosition;
    }

    private void OnEnable()
    {
        // 登場演出の途中で跳ね始めないよう、待ち時間を測り直す
        _startWaitTime = 0f;
        _elapsedTime = 0f;
    }

    private void OnDisable()
    {
        // 跳ねている途中で止まったまま残らないよう基準位置へ戻す
        _elapsedTime = 0f;
        ApplyHeight(0f);
    }

    private void Update()
    {
        if (!_isHopEnabled)
        {
            return;
        }

        float deltaTime = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        // 開始待ちの間は接地したままにしておく
        if (_startWaitTime < _startDelay)
        {
            _startWaitTime += deltaTime;
            ApplyHeight(0f);
            return;
        }

        // 跳ねている時間と休んでいる時間を合わせた長さが1周期になる
        float cycleDuration = _hopDuration + _pauseDuration;
        if (cycleDuration <= 0f)
        {
            // 0除算を避ける。どちらも0のときは跳ねさせない
            ApplyHeight(0f);
            return;
        }

        _elapsedTime += deltaTime;
        if (_elapsedTime >= cycleDuration)
        {
            _elapsedTime -= cycleDuration;
        }

        ApplyHeight(CalculateHeight(_elapsedTime));
    }

    /// <summary>
    /// 1周期内の経過時間から跳ね上がり量を求める。
    /// 跳ねている間は 0 から高さの頂点を通って 0 へ戻る山を描き、
    /// 静止時間の間は 0 のまま接地しているように見せる。
    /// </summary>
    private float CalculateHeight(float time)
    {
        if (_hopDuration <= 0f || time >= _hopDuration)
        {
            return 0f;
        }

        // sin の半周期を使うことで、上がりきる手前で減速する跳ねらしい動きになる
        float progress = time / _hopDuration;
        return Mathf.Sin(progress * Mathf.PI) * _hopHeight;
    }

    /// <summary>
    /// 基準位置からの高さを実際の位置へ反映する。
    /// </summary>
    private void ApplyHeight(float height)
    {
        if (_rectTransform == null)
        {
            return;
        }

        _rectTransform.anchoredPosition = new Vector2(_basePosition.x, _basePosition.y + height);
    }

    /// <summary>
    /// ホップの再生を切り替える。
    /// ホバー中だけ止めたい場合などに UIButtonBase のイベントから呼ぶ。
    /// </summary>
    public void SetHopEnabled(bool isEnabled)
    {
        _isHopEnabled = isEnabled;

        if (!_isHopEnabled)
        {
            _elapsedTime = 0f;
            ApplyHeight(0f);
        }
    }

    /// <summary>
    /// 現在の位置を新しい基準位置として設定し直す。
    /// 実行中にボタンの配置を変更した場合に呼ぶ。
    /// </summary>
    public void ResetBasePosition()
    {
        if (_rectTransform == null)
        {
            return;
        }

        _basePosition = _rectTransform.anchoredPosition;
        _elapsedTime = 0f;
    }
}
