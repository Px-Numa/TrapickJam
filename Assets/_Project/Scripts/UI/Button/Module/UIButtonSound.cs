using UnityEngine;

public class UIButtonSound : MonoBehaviour
{
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _hoverClip;
    [SerializeField] private AudioClip _clickClip;

    private void Awake()
    {
        if (_audioSource == null)
        {
            Debug.LogError("[UIButtonSound] AudioSource is not assigned.", this);
        }
    }

    public void PlayHover()
    {
        if (_audioSource == null || _hoverClip == null)
        {
            return;
        }

        _audioSource.PlayOneShot(_hoverClip);
    }

    public void PlayClick()
    {
        if (_audioSource == null || _clickClip == null)
        {
            return;
        }

        _audioSource.PlayOneShot(_clickClip);
    }
}
