using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CanvasGroup))]
public class SceneFader : MonoBehaviour
{
    [SerializeField] private float fadeDuration;
    [SerializeField] private AudioSource bgmSource;

    private CanvasGroup canvasGroup;
    private bool isFading; //フェード処理が進行中かどうか

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
    }

    private void Start()
    {
        canvasGroup.alpha = 1.0f; //シーンロード時のアルファ値
        if (bgmSource!=null)
            bgmSource.volume = 1.0f;  //シーンロード時の音量
        StartCoroutine(Fade(1.0f, 0.0f)); //フェードイン
    }

    public void FadeOutAndLoadScene(string sceneName)
    {
        if (isFading) return;
        StartCoroutine(FadeOutAndLoadSceneCoroutine(sceneName));
    }

    private IEnumerator FadeOutAndLoadSceneCoroutine(string sceneName)
    {
        isFading = true; //フェード開始

        // 画面をフェードアウト
        yield return Fade(0.0f, 1.0f);

        // フェードアウト完了後にシーンを切り替え
        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0.0f; //経過時間

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            canvasGroup.alpha = Mathf.Lerp(from, to, t);
            if (bgmSource != null)
                bgmSource.volume = 1.0f-canvasGroup.alpha;
            yield return null;
        }

        canvasGroup.alpha = to;
        if (bgmSource != null)
            bgmSource.volume = from;
        isFading = false; //フェード処理終了
    }
}
