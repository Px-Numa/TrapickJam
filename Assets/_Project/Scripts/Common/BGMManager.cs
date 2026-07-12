using System.Collections;
using UnityEngine;

/// <summary>
/// BGMの再生とフェードを担当するシングルトンコンポーネント。
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    [SerializeField, Min(0f)] private float _defaultFadeDuration = 1.0f; //フェードにかける時間(秒)(デフォルト)
    [SerializeField, Range(0f, 1f)] private float _targetVolume = 1.0f;

    private AudioSource _audioSource;

    private void Awake()
    {
        //シングルトン化と初期処理
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _audioSource = GetComponent<AudioSource>();
            _audioSource.loop = true;
            _audioSource.volume = _targetVolume;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 現在のBGMをフェードアウトして停止する。
    /// SceneController側から「画面フェードと同時に」使う想定。
    /// </summary>
    public IEnumerator FadeOutAsync(float? fadeDuration = null)
    {
        if (_audioSource == null) yield break;
        
        float duration = Mathf.Max(0f, fadeDuration ?? _defaultFadeDuration);

        if (!_audioSource.isPlaying || _audioSource.clip == null)
        {
            _audioSource.volume = _targetVolume;
            yield break;
        }

        float startVolume = _audioSource.volume;

        if (duration == 0f)
        {
            _audioSource.Stop();
            _audioSource.clip = null;
            _audioSource.volume = _targetVolume;
            yield break;
        }

        float elapsed = 0.0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _audioSource.volume = Mathf.Lerp(startVolume, 0.0f, t);
            yield return null;
        }

        _audioSource.Stop();
        _audioSource.clip = null;
        _audioSource.volume = _targetVolume;
    }

    /// <summary>
    /// 指定したAudioClipを新しいBGMとして再生し、フェードインする。
    /// </summary>
    public IEnumerator FadeInAsync(AudioClip clip, float? fadeDuration = null)
    {
        if (_audioSource == null || clip == null) yield break;

        float duration = Mathf.Max(0f, fadeDuration ?? _defaultFadeDuration);

        _audioSource.Stop();
        _audioSource.clip = clip;
        _audioSource.volume = 0.0f;
        _audioSource.Play();

        if (duration == 0f)
        {
            _audioSource.volume = _targetVolume;
            yield break;
        }

        float elapsed = 0.0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _audioSource.volume = Mathf.Lerp(0.0f, _targetVolume, t);
            yield return null;
        }

        _audioSource.volume = _targetVolume;
    }
}

