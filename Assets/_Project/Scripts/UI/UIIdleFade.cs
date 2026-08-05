using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 一定時間操作がないとUI要素を半透明にし、操作が入ると元の不透明度へ戻すモジュール。
/// タイトル画面を放置したときに背景を見せるために用いる。
///
/// 意図的に DOTween を使わず Update で不透明度を補間している。
/// 同じ CanvasGroup を <see cref="UIAppearAnimation"/> がトゥイーンで操作するため、
/// トゥイーン同士がぶつかって登場演出が潰れるのを避けるためである。
/// あわせて _startDelay を設け、登場演出が終わるまでは不透明度に一切触れない。
///
/// blocksRaycasts は変更しないため、半透明の状態でもボタンは操作できる。
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class UIIdleFade : MonoBehaviour
{
    [SerializeField]
    private float _startDelay = 2f; // 登場演出が終わるまでの待ち時間。この間は不透明度を操作しない

    [SerializeField]
    private float _idleDelay = 5f; // 無操作がこの秒数続いたら半透明にする

    [Range(0f, 1f)]
    [SerializeField]
    private float _fadedAlpha = 0.35f; // 半透明時の不透明度

    [SerializeField]
    private float _fadeOutDuration = 0.8f; // 半透明になりきるまでの時間

    [SerializeField]
    private float _fadeInDuration = 0.2f; // 操作で元に戻るまでの時間。戻りは速いほうが操作感が良い

    [SerializeField]
    private float _mouseMoveThreshold = 0.5f; // マウスが動いたとみなす1フレームの移動量

    [SerializeField]
    private bool _useUnscaledTime = true; // Time.timeScale の影響を受けずに動かすか

    private CanvasGroup _canvasGroup; // 不透明度の操作対象
    private float _startWaitTime; // 開始待ちの経過時間
    private float _idleTime; // 最後に操作されてからの経過時間
    private bool _hasStarted; // 開始待ちを終えたかどうか

    private void Awake()
    {
        // 毎フレーム参照するため起動時にキャッシュする
        _canvasGroup = GetComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        _startWaitTime = 0f;
        _idleTime = 0f;
        _hasStarted = false;
    }

    private void OnDisable()
    {
        // 半透明のまま止まって残らないよう戻す
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 1f;
        }
    }

    private void Update()
    {
        float deltaTime = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        // 登場演出と不透明度の操作がぶつからないよう、開始待ちの間は何もしない
        if (!_hasStarted)
        {
            _startWaitTime += deltaTime;
            if (_startWaitTime < _startDelay)
            {
                return;
            }

            _hasStarted = true;
        }

        if (HasUserInput())
        {
            _idleTime = 0f;
        }
        else
        {
            _idleTime += deltaTime;
        }

        float targetAlpha = _idleTime >= _idleDelay ? _fadedAlpha : 1f;

        // 半透明にするときと戻すときで速さを変える
        float duration = targetAlpha < _canvasGroup.alpha ? _fadeOutDuration : _fadeInDuration;
        // 不透明度の変化量を所要時間で割って1秒あたりの速さを求める。0除算を避けるため下限を設ける
        float alphaRange = Mathf.Max(1f - _fadedAlpha, 0.01f);
        float speed = alphaRange / Mathf.Max(duration, 0.01f);

        _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, speed * deltaTime);
    }

    /// <summary>
    /// この瞬間に何らかの操作が行われているかを判定する。
    /// </summary>
    private bool HasUserInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            // わずかな揺れで復帰しないようしきい値を設ける
            if (mouse.delta.ReadValue().sqrMagnitude > _mouseMoveThreshold * _mouseMoveThreshold)
            {
                return true;
            }

            if (mouse.press.isPressed)
            {
                return true;
            }

            if (mouse.scroll.ReadValue().sqrMagnitude > 0f)
            {
                return true;
            }
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed)
        {
            return true;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null && gamepad.wasUpdatedThisFrame)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// 待機時間の計測をやり直して即座に不透明へ戻す。
    /// 外部の操作を検知させたい場合に呼ぶ。
    /// </summary>
    public void NotifyUserInput()
    {
        _idleTime = 0f;
    }
}
