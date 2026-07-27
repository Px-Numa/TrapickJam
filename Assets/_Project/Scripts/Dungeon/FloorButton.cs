using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class FloorButton : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _pressFeedback;
    [SerializeField] private bool _playOnce = true;

    public event Action Pressed;

    private static readonly int PressHash =
        Animator.StringToHash("Press");

    private bool _hasPlayed;

    private void Reset()
    {
        Collider trigger = GetComponent<Collider>();
        trigger.isTrigger = true;

        _animator = GetComponentInChildren<Animator>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_playOnce && _hasPlayed)
        {
            return;
        }

        if (other.GetComponentInParent<PlayerMovement>() == null)
        {
            return;
        }

        if (_animator == null)
        {
            Debug.LogWarning(
                "ButtonのAnimatorが設定されていません。",
                this);
            return;
        }

        _hasPlayed = true;
        _animator.SetTrigger(PressHash);

        FeedbackPlayer.Play(
            _pressFeedback,
            transform.position,
            transform.forward
        );

        Pressed?.Invoke();
    }
}