using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class SceneFader : MonoBehaviour
{
    [SerializeField] private float _fadeDuration;
    [SerializeField] private AudioSource _bgmSource;

    private CanvasGroup _canvasGroup;
    private bool _isFading = false; //フェード処理が進行中かどうか
    public static SceneFader Instance { get; private set; }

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
        if (_bgmSource != null) _bgmSource.volume = 0.0f;
        
    }

    /// <summary>
    /// フェードインを行うコルーチン。
    /// </summary>
    public IEnumerator FadeInAsync()
    {
        if (_isFading) yield break;
        yield return FadeCoroutine(from: 1.0f, to: 0.0f);
        _canvasGroup.blocksRaycasts = false;
    }

    /// <summary>
    /// フェードアウトを行うコルーチン。
    /// </summary>
    public IEnumerator FadeOutAsync()
    {
        if (_isFading) yield break;
        _canvasGroup.blocksRaycasts = true;
        Debug.Log("フェードアウト開始");
        yield return FadeCoroutine(from: 0.0f, to: 1.0f);
        Debug.Log("完了");
    }

    /// <summary>
    /// フェード処理。from: 開始アルファ値、to: 終了アルファ値。
    /// </summary>
    private IEnumerator FadeCoroutine(float from, float to)
    {
        _isFading = true;
        float elapsed = 0.0f;

        // 初期値を確実にセット
        _canvasGroup.alpha = from;
        if (_bgmSource != null)
        {
            // BGM の初期音量はアルファに合わせて設定（1 - alpha など）
            _bgmSource.volume = 1.0f - _canvasGroup.alpha;
        }

        while (elapsed < _fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _fadeDuration);
            _canvasGroup.alpha = Mathf.Lerp(from, to, t);
            if (_bgmSource != null)
            {
                _bgmSource.volume = 1.0f - _canvasGroup.alpha;
            }
            yield return null;
        }

        _canvasGroup.alpha = to;
        if (_bgmSource != null)
        {
            _bgmSource.volume = 1.0f - _canvasGroup.alpha;
        }

        _isFading = false;
    }
}
