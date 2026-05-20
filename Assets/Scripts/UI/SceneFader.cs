using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CanvasGroup))]
public class SceneFader : MonoBehaviour
{
    [SerializeField] private float _fadeDuration;
    [SerializeField] private AudioSource _bgmSource;

    private CanvasGroup _canvasGroup;
    private bool _isFading = false; //フェード処理が進行中かどうか

    private void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
    }

    private void Start()
    {
        _canvasGroup.alpha = 1.0f; //シーンロード時のアルファ値
        if (_bgmSource!=null)
            _bgmSource.volume = 0.0f;  //シーンロード時の音量
        FadeIn(); //フェードイン
        
    }

    public void FadeIn()
    {
        StartCoroutine(FadeInCoroutine());
    }

    private IEnumerator FadeInCoroutine()
    {
        yield return Fade(1.0f, 0.0f); //フェードイン
        _isFading = false;
        _canvasGroup.blocksRaycasts = false;
    }

    public void FadeOutAndLoadScene(string sceneName)
    {
        if (_isFading) return;
        _canvasGroup.blocksRaycasts = true;
        StartCoroutine(FadeOutAndLoadSceneCoroutine(sceneName));
    }

    private IEnumerator FadeOutAndLoadSceneCoroutine(string sceneName)
    {
        yield return Fade(0.0f, 1.0f); //フェードアウト
        SceneManager.LoadScene(sceneName); // フェードアウト完了後にシーンを切り替え
    }

    private IEnumerator Fade(float from, float to)
    {
        _isFading = true; //フェード開始
        float elapsed = 0.0f; //経過時間

        while (elapsed < _fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _fadeDuration);
            _canvasGroup.alpha = Mathf.Lerp(from, to, t);
            if (_bgmSource != null)
                _bgmSource.volume = 1.0f-_canvasGroup.alpha;
            yield return null;
        }

        _canvasGroup.alpha = to;
        if (_bgmSource != null)
            _bgmSource.volume = from;
    }
}
