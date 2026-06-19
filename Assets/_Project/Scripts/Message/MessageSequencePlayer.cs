using UnityEngine;

public sealed class MessageSequencePlayer : MonoBehaviour
{
    [SerializeField] private MessageSequence _sequence;
    [SerializeField] private bool _playOnStart;

    private void Start()
    {
        if (_playOnStart)
        {
            Play();
        }
    }

    public void Play()
    {
        if (_sequence == null)
        {
            Debug.LogWarning("[MessageSequencePlayer] MessageSequence is not assigned.", this);
            return;
        }

        if (MessageManager.Instance == null)
        {
            Debug.LogError("[MessageSequencePlayer] MessageManager is not available.", this);
            return;
        }

        MessageManager.Instance.Enqueue(_sequence);
    }
}
