using UnityEngine;

// SensorArea 子のTriggerイベントを親のMagicPunchTrapへ中継する。
public sealed class MagicPunchSensorRelay : MonoBehaviour
{
    [SerializeField] private MagicPunchTrap _owner;

    private void Awake()
    {
        if (_owner == null)
        {
            _owner = GetComponentInParent<MagicPunchTrap>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        _owner?.OnSensorDetected(other);
    }
}
