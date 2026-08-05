using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// マウスカーソルの位置に応じて対象をわずかに移動させ、画面に奥行き感を出すモジュール。
///
/// 毎フレーム anchoredPosition を上書きするため、
/// DOTween などで同じ RectTransform の位置を動かす別モジュールとは同居できない。
/// タイトルロゴのように位置を扱う演出が既にある場合は、
/// 空の親オブジェクトを1段挟み、その親に本コンポーネントを取り付けること。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIMouseParallax : MonoBehaviour
{
    [SerializeField]
    private Vector2 _maxOffset = new Vector2(12f, 8f); // カーソルが画面端にあるときの最大移動量

    [SerializeField]
    private float _smoothing = 8f; // 追従の速さ。大きいほど速く追いつく

    [SerializeField]
    private bool _invert = true; // カーソルと逆方向へ動かすか。逆向きのほうが奥行きが出る

    [SerializeField]
    private bool _useUnscaledTime = true; // Time.timeScale の影響を受けずに動かすか

    private RectTransform _rectTransform; // 動かす対象
    private Vector2 _basePosition; // 移動の基準となる定位置
    private Vector2 _currentOffset; // 現在の移動量。滑らかに目標へ寄せる

    private void Awake()
    {
        // 毎フレーム参照するため起動時にキャッシュする
        _rectTransform = GetComponent<RectTransform>();
        _basePosition = _rectTransform.anchoredPosition;
    }

    private void OnDisable()
    {
        // ずれたまま止まらないよう基準位置へ戻す
        _currentOffset = Vector2.zero;

        if (_rectTransform != null)
        {
            _rectTransform.anchoredPosition = _basePosition;
        }
    }

    private void Update()
    {
        Vector2 targetOffset = CalculateTargetOffset();

        float deltaTime = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        // 補間係数が1を超えると目標を通り越して振動するため上限を1に抑える
        float t = Mathf.Clamp01(_smoothing * deltaTime);
        _currentOffset = Vector2.Lerp(_currentOffset, targetOffset, t);

        _rectTransform.anchoredPosition = _basePosition + _currentOffset;
    }

    /// <summary>
    /// カーソル位置から目標の移動量を求める。
    /// </summary>
    private Vector2 CalculateTargetOffset()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            // マウスが接続されていない環境では動かさない
            return Vector2.zero;
        }

        float screenWidth = Screen.width;
        float screenHeight = Screen.height;
        if (screenWidth <= 0f || screenHeight <= 0f)
        {
            // 0除算を避ける
            return Vector2.zero;
        }

        Vector2 mousePosition = mouse.position.ReadValue();

        // 画面中心を原点とした -1〜1 の値へ正規化する
        float normalizedX = Mathf.Clamp(mousePosition.x / screenWidth * 2f - 1f, -1f, 1f);
        float normalizedY = Mathf.Clamp(mousePosition.y / screenHeight * 2f - 1f, -1f, 1f);

        float direction = _invert ? -1f : 1f;
        return new Vector2(normalizedX * _maxOffset.x, normalizedY * _maxOffset.y) * direction;
    }

    /// <summary>
    /// 現在の位置を新しい基準位置として設定し直す。
    /// 実行中に配置を変更した場合に呼ぶ。
    /// </summary>
    public void ResetBasePosition()
    {
        if (_rectTransform == null)
        {
            return;
        }

        _basePosition = _rectTransform.anchoredPosition - _currentOffset;
    }
}
