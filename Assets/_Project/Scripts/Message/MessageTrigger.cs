using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class MessageTrigger : MonoBehaviour
{
    [SerializeField] private MessageSequence _sequence;
    [SerializeField] private bool _playOnce = true;

    private bool _hasPlayed;

    private void Reset()
    {
        // 侵入イベントとして使う前提なので、追加時にTriggerへ寄せておく。
        Collider trigger = GetComponent<Collider>();

        if (trigger != null)
        {
            trigger.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if ((_playOnce && _hasPlayed) || _sequence == null)
        {
            return;
        }

        if (other.GetComponentInParent<PlayerMovement>() == null)
        {
            return;
        }

        _hasPlayed = true;
        MessageManager.Instance?.Enqueue(_sequence);
    }
}
