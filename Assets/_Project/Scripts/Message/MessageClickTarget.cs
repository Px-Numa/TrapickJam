using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-1000)]
public sealed class MessageClickTarget : MonoBehaviour
{
    private static readonly HashSet<MessageClickTarget> ActiveTargets = new();

    [SerializeField] private MessageSequence _sequence;
    [Min(0.0f)]
    [SerializeField] private float _maxInteractionDistance = 2.5f;
    [SerializeField] private PlayerMovement _player;

    public static bool IsPlayerNearAnyTarget(PlayerMovement player)
    {
        if (player == null)
        {
            return false;
        }

        foreach (MessageClickTarget target in ActiveTargets)
        {
            if (target != null && target.IsWithinInteractionDistance(player))
            {
                return true;
            }
        }

        return false;
    }

    private void OnEnable()
    {
        ActiveTargets.Add(this);
    }

    private void OnDisable()
    {
        ActiveTargets.Remove(this);
    }

    private void Start()
    {
        if (_player == null)
        {
            _player = FindFirstObjectByType<PlayerMovement>();
        }
    }

    private void Update()
    {
        if (GameplayLock.IsLocked || _sequence == null)
        {
            return;
        }

        Mouse mouse = Mouse.current;

        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (!IsWithinInteractionDistance(_player))
        {
            return;
        }

        MessageManager.Instance?.Enqueue(_sequence);
    }

    private bool IsWithinInteractionDistance(PlayerMovement player)
    {
        if (player == null || _maxInteractionDistance <= 0.0f)
        {
            return true;
        }

        float maxDistanceSqr = _maxInteractionDistance * _maxInteractionDistance;
        return (player.transform.position - transform.position).sqrMagnitude <= maxDistanceSqr;
    }
}
