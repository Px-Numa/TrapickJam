using UnityEngine;

/// <summary>
/// ボタンのサウンド再生を担当するモジュール。
/// UIButtonBase(またはその派生クラス)のInspector上でイベントハンドラを登録する。
/// </summary>
public class UIButtonSound : MonoBehaviour
{
    private AudioSource _audioSource; // 音を再生する AudioSource

    [SerializeField]
    private AudioClip _hoverClip; // ホバー音

    [SerializeField]
    private AudioClip _clickClip; // クリック音

    private void Awake()
    {
        _audioSource = GameObject.Find("ButtonAudioSource")?.GetComponent<AudioSource>();
        if (_audioSource == null) Debug.LogError("ButtonAudioSourceオブジェクトが見つかりません。ヒエラルキー上に配置してください。", this);
    }

    /// <summary>
    /// ホバー音を再生する。
    /// </summary>
    public void PlayHover()
    {
        if (_hoverClip!=null) _audioSource?.PlayOneShot(_hoverClip);
    }

    /// <summary>
    /// クリック音を再生する。
    /// </summary>
    public void PlayClick()
    {
        if (_clickClip!=null) _audioSource?.PlayOneShot(_clickClip);
    }
}
