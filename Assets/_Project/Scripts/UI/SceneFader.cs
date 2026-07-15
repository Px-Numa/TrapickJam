using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class SceneFader : MonoBehaviour
{
    [SerializeField, Min(0f)] private float _defaultFadeDuration=0;

    private CanvasGroup _canvasGroup;
    private bool _isFading = false; //フェード処理が進行中かどうか
    public static SceneFader Instance { get; private set; }
    public float DefaultFadeDuration => _defaultFadeDuration;
    public bool IsFading => _isFading;

    private void Awake()
    {
        // シングルトン化
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _canvasGroup = GetComponent<CanvasGroup>();
        // 初期状態は黒（アルファ1）にしておき、SceneControllerが必要に応じてFadeInを呼ぶ
        _canvasGroup.alpha = 1.0f;
        _canvasGroup.blocksRaycasts = true;
        _isFading = false;
        
    }

    /// <summary>
    /// フェードインを行うコルーチン。
    /// </summary>
    public IEnumerator FadeInAsync(float? fadeDuration = null)
    {
        if (_isFading) yield break;
        yield return FadeCoroutine(from: 1.0f, to: 0.0f, fadeDuration: fadeDuration);
        _canvasGroup.blocksRaycasts = false;
    }

    /// <summary>
    /// フェードアウトを行うコルーチン。
    /// </summary>
    public IEnumerator FadeOutAsync(float? fadeDuration = null)
    {
        if (_isFading) yield break;
        _canvasGroup.blocksRaycasts = true;
        yield return FadeCoroutine(from: 0.0f, to: 1.0f, fadeDuration: fadeDuration);
    }

    /// <summary>
    /// フェード処理。from: 開始アルファ値、to: 終了アルファ値。
    /// </summary>
    private IEnumerator FadeCoroutine(float from, float to, float? fadeDuration = null)
    {
        _isFading = true;
        _canvasGroup.alpha = from;

        float duration = Mathf.Max(0f, fadeDuration ?? _defaultFadeDuration);

        // フェード時間が0なら即座に終了
        if (duration == 0f)
        {
            _canvasGroup.alpha = to;
            _isFading = false;
            yield break;
        }

        float elapsed = 0.0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _canvasGroup.alpha = Mathf.Lerp(from, to, t);
            yield return null;
        }

        _canvasGroup.alpha = to;
        _isFading = false;
    }
}
