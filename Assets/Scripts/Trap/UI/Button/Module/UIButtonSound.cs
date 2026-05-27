using UnityEngine;

/// <summary>
/// ボタンのサウンド再生を担当するモジュール。
/// UIButtonBase(またはその派生クラス)のInspector上でイベントハンドラを登録する。
/// </summary>
public class UIButtonSound : MonoBehaviour
{
    [SerializeField]
    private AudioSource _audioSource; // 音を再生する AudioSource

    [SerializeField]
    private AudioClip _hoverClip; // ホバー音

    [SerializeField]
    private AudioClip _clickClip; // クリック音

    private void Awake()
    {
        if (_audioSource == null) Debug.LogError("audioSourceが未設定です。", this);
    }

    /// <summary>
    /// ホバー音を再生する。
    /// </summary>
    public void PlayHover()
    {
        if (_hoverClip!=null) _audioSource.PlayOneShot(_hoverClip);
    }

    /// <summary>
    /// クリック音を再生する。
    /// </summary>
    public void PlayClick()
    {
        if (_clickClip!=null) _audioSource.PlayOneShot(_clickClip);
    }
}
