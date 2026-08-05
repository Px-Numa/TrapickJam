using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
[AddComponentMenu("TrapickJam/IHone Hint Trigger")]
public sealed class IhoneHintTrigger : MonoBehaviour
{
    [TextArea(3, 8)]
    [SerializeField] private string _message;
    [SerializeField] private Texture2D _characterImageOverride;
    [Tooltip("Use the shared default display duration when set to 0.")]
    [SerializeField, Min(0f)] private float _displayDurationOverride;
    [SerializeField] private bool _playOnce = true;
    [SerializeField, Min(0f)] private float _retriggerCooldown = 1f;

    private bool _hasPlayed;
    private float _nextPlayTime;

    private void Reset()
    {
        ConfigureCollider();
    }

    private void OnValidate()
    {
        ConfigureCollider();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null)
        {
            return;
        }

        Show();
    }

    public void Show()
    {
        if ((_playOnce && _hasPlayed) ||
            Time.unscaledTime < _nextPlayTime)
        {
            return;
        }

        bool wasShown = _displayDurationOverride > 0f
            ? IhoneHint.Show(
                _message,
                _displayDurationOverride,
                _characterImageOverride
            )
            : IhoneHint.Show(
                _message,
                _characterImageOverride
            );

        if (!wasShown)
        {
            return;
        }

        _hasPlayed = true;
        _nextPlayTime = Time.unscaledTime + _retriggerCooldown;
    }

    private void ConfigureCollider()
    {
        BoxCollider trigger = GetComponent<BoxCollider>();
        if (trigger != null)
        {
            trigger.isTrigger = true;
        }
    }
}
