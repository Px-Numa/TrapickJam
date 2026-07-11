using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LegTrap : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private int _damage = 10;
    [SerializeField] private float _stopDuration = 2f;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _triggerFeedback;

    private TrapInstance _trapInstance;
    private Collider _triggerCollider;
    private EnemyController _capturedEnemy;
    private bool _hasTriggered;
    private bool _effectApplied;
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
        _capturedEnemy = enemy;
        _triggerCollider.enabled = false;

        if (_animator != null)
        {
            _animator.ResetTrigger(ActivateHash);
            _animator.SetTrigger(ActivateHash);
        }
        else
        {
            ApplyTrapEffect();
        }
    }

    public void ApplyTrapEffect()
    {
        if (!_hasTriggered)
        {
            return;
        }

        if (_effectApplied)
        {
            return;
        }

        _effectApplied = true;

        if (_capturedEnemy != null)
        {
            FeedbackPlayer.Play(_triggerFeedback, _capturedEnemy.transform.position, transform.forward);
            _capturedEnemy.TakeDamage(_damage);
            _capturedEnemy.ApplyStun(_stopDuration);
        }

        StartCoroutine(RemoveAfterStun());
    }

    private IEnumerator RemoveAfterStun()
    {
        if (_stopDuration > 0f)
        {
            yield return new WaitForSeconds(_stopDuration);
        }

        _trapInstance?.Collect();
    }
}
