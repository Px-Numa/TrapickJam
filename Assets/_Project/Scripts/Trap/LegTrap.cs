using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LegTrap : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private int _damage = 10;
    [SerializeField] private float _stopDuration = 2f;
    [SerializeField] private float _damageDelay = 0f;
    [SerializeField] private Animator _animator;
    [SerializeField] private RuntimeAnimatorController _closeAnimatorController;

    private TrapInstance _trapInstance;
    private Collider _triggerCollider;
    private bool _hasTriggered;
    private static readonly int ActivateHash = Animator.StringToHash("Activate");

    private void Awake()
    {
        _trapInstance = GetComponentInParent<TrapInstance>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_hasTriggered)
        {
            return;
        }

        EnemyController enemy = other.GetComponentInParent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        _hasTriggered = true;
        _triggerCollider.enabled = false;

        if (_animator != null)
        {
            if (_closeAnimatorController != null)
            {
                _animator.runtimeAnimatorController = _closeAnimatorController;
            }

            _animator.ResetTrigger(ActivateHash);
            _animator.SetTrigger(ActivateHash);
        }

        StartCoroutine(TriggerTrap(enemy));
    }

    private IEnumerator TriggerTrap(EnemyController enemy)
    {
        if (_damageDelay > 0f)
        {
            yield return new WaitForSeconds(_damageDelay);
        }

        if (enemy != null)
        {
            enemy.TakeDamage(_damage);
            enemy.ApplyStun(_stopDuration);
        }

        if (_stopDuration > 0f)
        {
            yield return new WaitForSeconds(_stopDuration);
        }

        _trapInstance?.Collect();
    }
}
